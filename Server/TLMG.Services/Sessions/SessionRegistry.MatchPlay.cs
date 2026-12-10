using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Authorization;
using TLMG.Services.Helpers;
using TLMG.Services.Match;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private readonly Dictionary<int, MatchChannel> _matchChannelsByUserId = new Dictionary<int, MatchChannel>();
        private readonly Dictionary<string, int> _matchUserIdsByChannelId = new Dictionary<string, int>();

        public MatchDelivery SubscribeToMatch(
            SessionChannelCaller caller,
            Guid matchId,
            IMatchManagerCallback callback)
        {
            MatchDelivery matchDelivery;

            lock (_sessionsLock)
            {
                PlayerSession playerSession;

                matchDelivery = MatchDelivery.CreateRejected(
                    ErrorKeys.Common.InvalidSession);

                if (TryValidateMatchIdentityInLock(caller, out playerSession)
                    && callback != null)
                {
                    MatchRecord matchRecord;

                    OperationResult result = ValidateMatchSubscriptionInLock(
                        playerSession.UserId,
                        matchId,
                        out matchRecord);

                    if (result.IsSuccess)
                    {
                        matchDelivery = SubscribeInLock(
                            caller, matchRecord, callback);

                        if (matchDelivery.IsSuccess)
                        {
                            LogMatchSubscription(playerSession, matchId);
                        }
                    }
                    else
                    {
                        matchDelivery = MatchDelivery.CreateRejected(
                            result.ErrorKey);
                    }
                }
            }

            PersistPendingMatchFinalizations();

            return matchDelivery;
        }

        private static void LogMatchSubscription(
    PlayerSession session, Guid matchId)
        {
            _log.InfoFormat(
                "El jugador {0} (ID: {1}, rol: {2}) " +
                "se suscribió a la partida {3}.",
                session.Nickname,
                session.UserId,
                session.Role,
                matchId);
        }

        public MatchDelivery PlaceCard(SessionChannelCaller caller, MatchCardKind card)
        {
            OperationResult PlaceCardAction(MatchRecord matchRecord, int userId, DateTime nowUtc)
            {
                OperationResult result = PlaceCardInEngineInLock(matchRecord, userId, card);

                return result;
            }

            MatchDelivery matchDelivery = RunMatchAction(caller, PlaceCardAction);

            return matchDelivery;
        }

        public MatchDelivery PlaceBet(SessionChannelCaller caller, int betValue)
        {
            OperationResult PlaceBetAction(MatchRecord matchRecord, int userId, DateTime nowUtc)
            {
                OperationResult result = PlaceBetInEngineInLock(matchRecord, userId, betValue);

                return result;
            }

            MatchDelivery matchDelivery = RunMatchAction(caller, PlaceBetAction);

            return matchDelivery;
        }

        public MatchDelivery WithdrawFromBet(SessionChannelCaller caller)
        {
            OperationResult WithdrawAction(MatchRecord matchRecord, int userId, DateTime nowUtc)
            {
                OperationResult result = WithdrawFromBetInEngineInLock(matchRecord, userId);

                return result;
            }

            MatchDelivery matchDelivery = RunMatchAction(caller, WithdrawAction);

            return matchDelivery;
        }

        public MatchDelivery RevealCard(SessionChannelCaller caller, int pileOwnerUserId)
        {
            OperationResult RevealAction(MatchRecord matchRecord, int userId, DateTime nowUtc)
            {
                ChallengeRevealStatus revealStatus =
                    matchRecord.MatchState.RevealCard(userId, pileOwnerUserId, nowUtc);
                OperationResult result = CreateOperationResult(
                    MatchErrorKeys.IsAcceptedReveal(revealStatus), MatchErrorKeys.FindErrorKey(revealStatus));

                if (result.IsSuccess && matchRecord.LastChallenge != null)
                {
                    RecordRevealInLock(matchRecord, revealStatus);
                }

                return result;
            }

            MatchDelivery matchDelivery = RunMatchAction(caller, RevealAction);

            return matchDelivery;
        }

        public MatchDelivery ChoosePunishmentCard(SessionChannelCaller caller, int cardIndex)
        {
            OperationResult ChooseAction(MatchRecord matchRecord, int userId, DateTime nowUtc)
            {
                int engineIndex = cardIndex;
                OperationResult result = new OperationResult { ErrorKey = MatchErrorKeys.CardIndexNotValid };

                if (!IsBlindChooser(matchRecord, userId)
                    || TryTranslateBlindSlot(matchRecord.BlindSlotOrder, cardIndex, out engineIndex))
                {
                    PunishmentStatus punishmentStatus =
                        matchRecord.MatchState.ChoosePunishmentCard(userId, engineIndex, nowUtc);
                    result = CreateOperationResult(
                        punishmentStatus == PunishmentStatus.CardRemoved,
                        MatchErrorKeys.FindErrorKey(punishmentStatus));
                }

                if (result.IsSuccess)
                {
                    matchRecord.LastChallenge?.ResolvePunishment(MatchPunishmentResolution.ChosenByChooser);
                    DiscardEndedBlindSlots(matchRecord);
                }

                return result;
            }

            MatchDelivery matchDelivery = RunMatchAction(caller, ChooseAction);

            return matchDelivery;
        }

        public bool SweepAndRemoveMatchChannel(string channelId, IMatchManagerCallback closedCallback,
            out IReadOnlyList<Action> notifications)
        {
            List<Action> pending = CollectConnectionDeadlineNotifications(true);
            bool wasRemoved = RemoveMatchChannel(channelId, closedCallback, out IReadOnlyList<MatchViewDelivery> views);
            PersistPendingKickVotings();
            pending.AddRange(SessionNotificationHelper.CreateMatchViewNotifications(views));
            notifications = pending.AsReadOnly();
            return wasRemoved;
        }

        public bool RemoveMatchChannel(string channelId, IMatchManagerCallback closedCallback)
        {
            bool wasRemoved = RemoveMatchChannel(channelId, closedCallback, out _);

            return wasRemoved;
        }

        public bool RemoveMatchChannel(string channelId, IMatchManagerCallback closedCallback,
            out IReadOnlyList<MatchViewDelivery> deliveries)
        {
            bool wasRemoved = false;
            deliveries = _noMatchViewDeliveries;

            lock (_sessionsLock)
            {
                DateTime nowUtc = _readUtcNow();
                int userId = 0;

                if (PlayerExit.IsUtc(nowUtc) && !string.IsNullOrEmpty(channelId)
                    && _matchUserIdsByChannelId.TryGetValue(channelId, out userId))
                {
                    wasRemoved = ReferenceEquals(_matchChannelsByUserId[userId].Callback, closedCallback);
                }

                if (wasRemoved)
                {
                    MatchChannel channel = _matchChannelsByUserId[userId];
                    if (_matchesById.TryGetValue(channel.MatchId, out MatchRecord match))
                    {
                        bool hasStateChanged = ExpireMatchDeadlinesInLock(match, nowUtc);
                        wasRemoved = TryDetachMatchLinkInLock(match, userId, nowUtc);
                        hasStateChanged |= wasRemoved && IsAwaitingReturnInLock(match, userId);
                        hasStateChanged |= EvaluateCollectiveLossInLock(match, nowUtc);
                        if (hasStateChanged)
                        {
                            match.Version++;
                            deliveries = CreateViewDeliveriesInLock(match);
                        }
                    }
                    else
                    {
                        RemoveMatchChannelOfUserInLock(userId);
                    }
                }
            }

            PersistPendingMatchFinalizations();
            return wasRemoved;
        }

        private bool TryDetachMatchLinkInLock(MatchRecord match, int userId, DateTime nowUtc)
        {
            bool canDetach = match.Disconnections.ContainsKey(userId) || !HasActiveParticipationInLock(userId)
                || OpenMatchGraceInLock(match, userId, nowUtc);
            if (canDetach)
            {
                RemoveMatchChannelOfUserInLock(userId);
            }

            return canDetach;
        }

        private static bool IsMatchChannelOfCaller(MatchChannel matchChannel, SessionChannelCaller caller)
        {
            bool isSameSession = matchChannel.SessionToken == caller.SessionToken;
            bool isSameChannel = matchChannel.ChannelId == caller.ChannelId;

            bool isMatchChannel = isSameSession && isSameChannel;

            return isMatchChannel;
        }

        private static int FindHandCardCount(MatchState matchState, int playerId)
        {
            MatchPlayer player = (from matchPlayer in matchState.Players
                                  where matchPlayer.PlayerId == playerId
                                  select matchPlayer).First();
            int handCardCount = player.HandCards.Count;

            return handCardCount;
        }

        private static bool IsBlindChooser(MatchRecord matchRecord, int userId)
        {
            PendingPunishment pendingPunishment = matchRecord.MatchState.PendingPunishment;
            bool hasBlindSlots = pendingPunishment != null && matchRecord.BlindSlotOrder != null;

            bool isBlindChooser = hasBlindSlots && pendingPunishment.ChooserPlayerId == userId;

            return isBlindChooser;
        }

        private static bool TryTranslateBlindSlot(int[] blindSlotOrder, int slot, out int engineIndex)
        {
            bool isValid = slot >= 0 && slot < blindSlotOrder.Length;
            engineIndex = slot;

            if (isValid)
            {
                engineIndex = blindSlotOrder[slot];
            }

            return isValid;
        }

        private static OperationResult CreateOperationResult(bool isAccepted, string rejectionKey)
        {
            OperationResult result = new OperationResult { ErrorKey = rejectionKey };
            if (isAccepted)
            {
                result.IsSuccess = true;
                result.ErrorKey = string.Empty;
            }

            return result;
        }

        private MatchDelivery RunMatchAction(SessionChannelCaller caller, MatchAction matchAction)
        {
            MatchDelivery matchDelivery;

            lock (_sessionsLock)
            {
                PlayerSession playerSession;
                MatchRecord matchRecord;
                OperationResult result = ValidateMatchActionInLock(caller, out playerSession, out matchRecord);

                if (result.IsSuccess)
                {
                    matchDelivery = ApplyMatchActionInLock(matchRecord, playerSession.UserId, matchAction);
                }
                else
                {
                    matchDelivery = MatchDelivery.CreateRejected(result.ErrorKey);
                }
            }

            PersistPendingMatchFinalizations();
            return matchDelivery;
        }

        private static bool IsReconnectionPending(MatchRecord matchRecord)
        {
            bool isIndividualReconnectionPending = matchRecord.Disconnections.Count != 0
                && matchRecord.MatchState.Phase != RoundPhase.MatchFinished;
            bool isReconnectionPending = isIndividualReconnectionPending
                || matchRecord.CollectiveLossDeadlineUtc.HasValue;

            return isReconnectionPending;
        }

        private MatchDelivery ApplyMatchActionInLock(MatchRecord matchRecord, int userId, MatchAction matchAction)
        {
            DateTime nowUtc = _readUtcNow();
            bool hasExpired = ExpireMatchDeadlinesInLock(matchRecord, nowUtc);
            OperationResult result;
            if (!PlayerExit.IsUtc(nowUtc))
            {
                result = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };
            }
            else if (IsReconnectionPending(matchRecord))
            {
                result = new OperationResult { ErrorKey = MatchErrorKeys.ReconnectionPending };
            }
            else if (matchRecord.Kitten != null && !matchRecord.Kitten.IsResolved)
            {
                result = new OperationResult { ErrorKey = MatchErrorKeys.FugitiveKittenInProgress };
            }
            else
            {
                result = matchAction(matchRecord, userId, nowUtc);
            }
            IReadOnlyList<MatchViewDelivery> viewDeliveries = _noMatchViewDeliveries;

            if (hasExpired || result.IsSuccess)
            {
                matchRecord.Version++;
                viewDeliveries = CreateViewDeliveriesInLock(matchRecord);
            }

            MatchDelivery matchDelivery;

            if (result.IsSuccess)
            {
                matchDelivery = MatchDelivery.CreateAccepted(viewDeliveries);
            }
            else
            {
                matchDelivery = MatchDelivery.CreateRejected(result.ErrorKey, viewDeliveries);
            }

            return matchDelivery;
        }

        private MatchDelivery SubscribeInLock(
            SessionChannelCaller caller,
            MatchRecord matchRecord,
            IMatchManagerCallback callback)
        {
            PlayerSession session = _sessionsByToken[caller.SessionToken];
            int userId = session.UserId;
            MatchDelivery matchDelivery;
            DateTime nowUtc = _readUtcNow();
            bool hasExpired = ExpireMatchDeadlinesInLock(matchRecord, nowUtc);
            bool hasLeftMatch = (from player in matchRecord.MatchState.Players
                                 where player.PlayerId == userId && player.HasLeftMatch
                                 select player).Any();

            bool wasAwaitingReturn = IsAwaitingReturnInLock(matchRecord, userId);
            bool canSubscribe = !hasLeftMatch && ResumeMatchSubscriptionInLock(matchRecord, userId, nowUtc);

            if (!canSubscribe)
            {
                string rejectionKey = ErrorKeys.Common.Unexpected;
                if (hasLeftMatch)
                {
                    rejectionKey = MatchErrorKeys.NotInMatch;
                }

                IReadOnlyList<MatchViewDelivery> rejectedViews = _noMatchViewDeliveries;
                if (hasExpired)
                {
                    matchRecord.Version++;
                    rejectedViews = CreateViewDeliveriesInLock(matchRecord);
                }

                matchDelivery = MatchDelivery.CreateRejected(rejectionKey, rejectedViews);
            }
            else
            {
                hasExpired |= wasAwaitingReturn;
                hasExpired |= ResumePausedPunishmentInLock(matchRecord, nowUtc);

                if (hasExpired)
                {
                    matchRecord.Version++;
                }

                if (UpdateKittenClockInLock(matchRecord, nowUtc) && !hasExpired)
                {
                    matchRecord.Version++;
                    hasExpired = true;
                }

                RemoveMatchChannelOfUserInLock(userId);
                _matchChannelsByUserId[userId] =
                    new MatchChannel(caller.SessionToken, caller.ChannelId, matchRecord.MatchId, callback);
                _matchUserIdsByChannelId[caller.ChannelId] = userId;
                TrackLinkInLock(session, HeartbeatChannel.Match, caller.ChannelId);
                matchRecord.LinkedUserIds.Add(userId);
                hasExpired |= CompleteCollectiveRecoveryInLock(matchRecord, nowUtc);
                IReadOnlyList<MatchViewDelivery> viewDeliveries;

                if (hasExpired)
                {
                    viewDeliveries = CreateViewDeliveriesInLock(matchRecord);
                }
                else
                {
                    MatchViewDelivery ownView = CreateViewDeliveryInLock(matchRecord, userId, callback);
                    viewDeliveries = new List<MatchViewDelivery> { ownView }.AsReadOnly();
                }

                matchDelivery = MatchDelivery.CreateAccepted(viewDeliveries);
            }

            return matchDelivery;
        }

        private static bool IsAcceptedResume(PunishmentStatus status)
        {
            return IsResumedOrCardRemoved(status) || IsPunishmentNotActive(status);
        }

        private bool ResumeMatchSubscriptionInLock(MatchRecord matchRecord, int userId, DateTime nowUtc)
        {
            bool canSubscribe;
            bool isCollectiveMember = matchRecord.CollectiveLossDeadlineUtc.HasValue
                && matchRecord.Disconnections.ContainsKey(userId);

            if (isCollectiveMember)
            {
                canSubscribe = PlayerExit.IsUtc(nowUtc) && nowUtc < matchRecord.CollectiveLossDeadlineUtc.Value;
            }
            else
            {
                canSubscribe = AcceptIndividualReturnInLock(matchRecord, userId, nowUtc);
            }

            return canSubscribe;
        }

        private static bool AcceptIndividualReturnInLock(MatchRecord matchRecord, int userId, DateTime nowUtc)
        {
            bool canSubscribe = PlayerExit.IsUtc(nowUtc);
            if (canSubscribe && matchRecord.Disconnections.TryGetValue(userId, out PlayerExit exit)
                && matchRecord.MatchState.Phase != RoundPhase.MatchFinished)
            {
                canSubscribe = nowUtc < exit.EffectiveAtUtc;
            }

            if (canSubscribe)
            {
                matchRecord.AwaitingFirstLink.Remove(userId);
                matchRecord.Disconnections.Remove(userId);
            }

            return canSubscribe;
        }

        private OperationResult ValidateMatchSubscriptionInLock(int userId, Guid matchId, out MatchRecord matchRecord)
        {
            bool hasMatchParticipation = _matchesById.TryGetValue(matchId, out matchRecord)
                && HasMatchParticipationInLock(userId, matchRecord);
            return CreateOperationResult(hasMatchParticipation, MatchErrorKeys.NotInMatch);
        }

        private OperationResult ValidateMatchActionInLock(
            SessionChannelCaller caller,
            out PlayerSession playerSession,
            out MatchRecord matchRecord)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.InvalidSession };
            matchRecord = null;
            if (TryValidateMatchIdentityInLock(caller, out playerSession))
            {
                MatchChannel channel;
                if (!_matchChannelsByUserId.TryGetValue(playerSession.UserId, out channel))
                {
                    result.ErrorKey = MatchErrorKeys.NotSubscribed;
                }
                else if (IsMatchChannelOfCaller(channel, caller))
                {
                    result = ValidateMatchSubscriptionInLock(playerSession.UserId, channel.MatchId, out matchRecord);
                }
            }

            return result;
        }

        private bool TryValidateMatchIdentityInLock(SessionChannelCaller caller, out PlayerSession playerSession)
        {
            bool isValid = false;
            playerSession = null;
            int channelUserId;

            if (caller != null && caller.HasSessionAndChannel
                && _sessionsByToken.TryGetValue(caller.SessionToken, out playerSession))
            {
                bool hasAccountIdentity = playerSession.UserId != LobbyMembershipChange.NoUserId;
                bool isChannelOfOtherUser = _matchUserIdsByChannelId.TryGetValue(caller.ChannelId, out channelUserId)
                    && channelUserId != playerSession.UserId;

                if (hasAccountIdentity && !isChannelOfOtherUser)
                {
                    isValid = true;
                }
            }

            return isValid;
        }

        private bool HasMatchParticipationInLock(int userId, MatchRecord matchRecord)
        {
            bool hasParticipation = false;
            int currentRoomId;

            bool isParticipant = matchRecord.ParticipantUserIds.Contains(userId);

            if (isParticipant && _roomIdsByUserId.TryGetValue(userId, out currentRoomId)
                && currentRoomId == matchRecord.RoomId)
            {
                bool isRoomOfMatch = _startsByRoomId[currentRoomId].MatchId == matchRecord.MatchId;

                if (isRoomOfMatch)
                {
                    hasParticipation = true;
                }
            }

            return hasParticipation;
        }

        private OperationResult PlaceCardInEngineInLock(MatchRecord matchRecord, int userId, MatchCardKind card)
        {
            OperationResult result = new OperationResult { ErrorKey = MatchErrorKeys.CardNotValid };
            CardKind engineCard;

            if (MatchViewHelper.TryConvertToEngineCard(card, out engineCard))
            {
                CardPlacementStatus placementStatus = matchRecord.MatchState.PlaceCard(userId, engineCard);
                result = CreateOperationResult(
                    placementStatus == CardPlacementStatus.Placed, MatchErrorKeys.FindErrorKey(placementStatus));

                if (result.IsSuccess)
                {
                    matchRecord.LastChallenge = null;
                }
            }

            return result;
        }

        private OperationResult PlaceBetInEngineInLock(MatchRecord matchRecord, int userId, int betValue)
        {
            MatchState matchState = matchRecord.MatchState;
            bool isOpening = matchState.Phase != RoundPhase.Betting;
            BetActionStatus betStatus;

            if (isOpening)
            {
                betStatus = matchState.OpenBet(userId, betValue);
            }
            else
            {
                betStatus = matchState.RaiseBet(userId, betValue);
            }

            OperationResult result = CreateOperationResult(
                betStatus == BetActionStatus.Accepted, MatchErrorKeys.FindErrorKey(betStatus));

            if (result.IsSuccess && isOpening)
            {
                matchRecord.LastChallenge = null;
            }

            return result;
        }

        private OperationResult WithdrawFromBetInEngineInLock(MatchRecord matchRecord, int userId)
        {
            MatchState matchState = matchRecord.MatchState;
            BetActionStatus betStatus = matchState.WithdrawFromBet(userId);
            OperationResult result = CreateOperationResult(
                betStatus == BetActionStatus.Accepted, MatchErrorKeys.FindErrorKey(betStatus));

            if (result.IsSuccess && matchState.Phase == RoundPhase.ChallengeReady)
            {
                matchRecord.LastChallenge =
                    MatchChallengeRecord.Begin(matchState.BetLeader.PlayerId, matchState.CurrentBet);
            }

            return result;
        }

        private void RecordRevealInLock(MatchRecord matchRecord, ChallengeRevealStatus revealStatus)
        {
            ChallengeResolution resolution = matchRecord.MatchState.Resolution;
            MatchChallengeRecord challenge = matchRecord.LastChallenge;
            challenge.RecordReveal(
                resolution.LastRevealedPlayerId.Value,
                MatchViewHelper.ConvertToContractCard(resolution.LastRevealedCard.Value));

            if (revealStatus == ChallengeRevealStatus.ChallengeSucceeded)
            {
                challenge.MarkSucceeded();
            }
            else if (revealStatus == ChallengeRevealStatus.ChallengeFailed)
            {
                RecordFailedChallengeInLock(matchRecord, challenge);
            }
        }

        private void RecordFailedChallengeInLock(MatchRecord matchRecord, MatchChallengeRecord challenge)
        {
            MatchState matchState = matchRecord.MatchState;
            PendingPunishment pendingPunishment = matchState.PendingPunishment;

            if (pendingPunishment != null)
            {
                challenge.MarkFailed(
                    pendingPunishment.ChooserPlayerId,
                    pendingPunishment.PunishedPlayerId,
                    MatchPunishmentResolution.Pending);
                matchRecord.BlindSlotOrder = null;

                if (pendingPunishment.IsBlindChoice)
                {
                    int punishedCardCount = FindHandCardCount(matchState, pendingPunishment.PunishedPlayerId);
                    matchRecord.BlindSlotOrder = CreateBlindSlotOrder(punishedCardCount);
                }
            }
            else
            {
                PendingPunishment appliedPunishment = matchState.LastPunishment;
                challenge.MarkFailed(
                    appliedPunishment.ChooserPlayerId,
                    appliedPunishment.PunishedPlayerId,
                    MatchPunishmentResolution.SingleLifeNoChoice);
                matchRecord.BlindSlotOrder = null;
            }
        }

        private int[] CreateBlindSlotOrder(int cardCount)
        {
            int[] slotOrder = Enumerable.Range(0, cardCount).ToArray();

            for (int slotNumber = cardCount - 1; slotNumber > 0; slotNumber--)
            {
                int swapNumber = _pickRandomIndex(slotNumber + 1);
                int swappedIndex = slotOrder[slotNumber];
                slotOrder[slotNumber] = slotOrder[swapNumber];
                slotOrder[swapNumber] = swappedIndex;
            }

            return slotOrder;
        }

        private IReadOnlyList<MatchViewDelivery> CreateViewDeliveriesInLock(MatchRecord matchRecord)
        {
            QueueMatchFinalizationInLock(matchRecord);
            List<MatchViewDelivery> viewDeliveries = new List<MatchViewDelivery>();

            foreach (int userId in matchRecord.ParticipantUserIds)
            {
                MatchChannel matchChannel;

                if (_matchChannelsByUserId.TryGetValue(userId, out matchChannel)
                    && matchChannel.MatchId == matchRecord.MatchId)
                {
                    viewDeliveries.Add(CreateViewDeliveryInLock(matchRecord, userId, matchChannel.Callback));
                }
            }

            IReadOnlyList<MatchViewDelivery> readOnlyViewDeliveries = viewDeliveries.AsReadOnly();

            return readOnlyViewDeliveries;
        }

        private MatchViewDelivery CreateViewDeliveryInLock(
            MatchRecord matchRecord,
            int userId,
            IMatchManagerCallback callback)
        {
            MatchViewContext viewContext = new MatchViewContext(
                matchRecord.MatchId,
                matchRecord.Version,
                matchRecord.MatchState,
                matchRecord.ParticipantNicknames,
                matchRecord.ParticipantAvatarKeys,
                matchRecord.LastChallenge,
                matchRecord.GuestUserIds);
            MatchView matchView = MatchViewHelper.CreateMatchView(viewContext, userId);
            DateTime nowUtc = _readUtcNow();
            matchView.ServerTimeUtc = nowUtc;
            if (matchView.Phase != MatchRoundPhase.MatchFinished)
            {
                matchView.ReconnectDeadlinesUtc = CreateReconnectDeadlinesInLock(matchRecord);
                bool hasOnlyInitialLinksPending = matchRecord.AwaitingFirstLink.Count != 0
                    && matchRecord.Disconnections.Count == 0;
                matchView.IsWaitingForInitialLinks = HasUnresolvedKitten(matchRecord) && hasOnlyInitialLinksPending;
            }

            if (matchRecord.Disconnections.Count != 0)
            {
                matchView.CanPlaceCard = false;
                matchView.CanPlaceBet = false;
                matchView.CanWithdrawFromBet = false;
                matchView.CanRevealCard = false;
                matchView.CanChoosePunishmentCard = false;
            }
            matchView.FugitiveKitten = CreateFugitiveKittenViewInLock(matchRecord, nowUtc);
            MatchViewDelivery viewDelivery = new MatchViewDelivery(callback, matchView);

            return viewDelivery;
        }

        private Dictionary<int, DateTime> CreateReconnectDeadlinesInLock(MatchRecord matchRecord)
        {
            Dictionary<int, DateTime> reconnectDeadlinesUtc = new Dictionary<int, DateTime>();

            foreach (KeyValuePair<int, PlayerExit> disconnection in matchRecord.Disconnections)
            {
                if (IsAwaitingReturnInLock(matchRecord, disconnection.Key))
                {
                    DateTime deadlineUtc = FindReconnectDeadline(matchRecord, disconnection.Value);
                    reconnectDeadlinesUtc.Add(disconnection.Key, deadlineUtc);
                }
            }

            return reconnectDeadlinesUtc;
        }

        private void RemoveMatchChannelOfUserInLock(int userId)
        {
            MatchChannel matchChannel;

            if (_matchChannelsByUserId.TryGetValue(userId, out matchChannel))
            {
                _matchUserIdsByChannelId.Remove(matchChannel.ChannelId);
                _matchChannelsByUserId.Remove(userId);
            }
        }

        private delegate OperationResult MatchAction(MatchRecord matchRecord, int userId, DateTime nowUtc);

        private static bool IsResumedOrCardRemoved(PunishmentStatus status)
        {
            return status == PunishmentStatus.Resumed || status == PunishmentStatus.CardRemoved;
        }

        private static bool IsPunishmentNotActive(PunishmentStatus status)
        {
            return status == PunishmentStatus.NoPunishmentPending
                || status == PunishmentStatus.PunishmentNotSuspended;
        }

        private static bool HasUnresolvedKitten(MatchRecord matchRecord)
        {
            return matchRecord.Kitten != null && !matchRecord.Kitten.IsResolved;
        }
    }
}