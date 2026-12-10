using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private const int InitialMatchVersion = 1;
        private const int ReconnectGraceSeconds = 15;
        private const int FirstMatchLinkSeconds = 9;

        private static readonly IReadOnlyList<MatchViewDelivery> _noMatchViewDeliveries =
            new List<MatchViewDelivery>().AsReadOnly();

        private readonly Dictionary<Guid, MatchRecord> _matchesById = new Dictionary<Guid, MatchRecord>();

        public ResultWithNotification<SessionRecovery> GetRecoveryContext(string sessionToken)
        {
            SessionRecovery recoveryContextResult = new SessionRecovery
            {
                ErrorKey = TLMG.Domain.Constants.ErrorKeys.Common.InvalidSession
            };

            List<Action> notifications = new List<Action>();
            int? knownUserId = null;

            lock (_sessionsLock)
            {
                DateTime nowUtc = _readUtcNow();

                if (!string.IsNullOrEmpty(sessionToken)
                    && _sessionsByToken.TryGetValue(sessionToken, out PlayerSession requestedSession))
                {
                    knownUserId = requestedSession.UserId;
                    EvaluateHeartbeatDeadlinesInLock(nowUtc, notifications, true);
                }

                if (!string.IsNullOrEmpty(sessionToken)
                    && _sessionsByToken.TryGetValue(sessionToken, out PlayerSession session))
                {
                    session.LastActivityUtc = nowUtc;
                    recoveryContextResult.IsSuccess = true;
                    recoveryContextResult.ErrorKey = string.Empty;

                    MatchRecord match = FindRecoverableMatchInLock(session.UserId);

                    if (match != null)
                    {
                        recoveryContextResult.RoomId = match.RoomId;
                        recoveryContextResult.MatchId = match.MatchId;
                    }
                }
            }

            if (recoveryContextResult.IsSuccess)
            {
                _log.DebugFormat(
                    "Consulta de recuperación aceptada para el jugador {0}. " +
                    "La sesión continúa vigente.",
                    knownUserId);
            }
            else if (knownUserId.HasValue)
            {
                _log.WarnFormat(
                    "Se rechazó la recuperación del jugador {0}. " +
                    "Su sesión dejó de estar vigente durante la evaluación de plazos.",
                    knownUserId.Value);
            }
            else
            {
                _log.Warn(
                    "Se rechazó una solicitud de recuperación. " +
                    "La sesión solicitada no está vigente en esta ejecución del servidor.");
            }

            PersistPendingMatchFinalizations();

            ResultWithNotification<SessionRecovery> recoveryContext =
                new ResultWithNotification<SessionRecovery>(
                    recoveryContextResult,
                    notifications.AsReadOnly());

            return recoveryContext;
        }

        internal MatchSnapshot FindMatchOfParticipant(Guid matchId, int userId)
        {
            MatchSnapshot matchSnapshot = null;

            lock (_sessionsLock)
            {
                MatchRecord matchRecord;

                if (_matchesById.TryGetValue(matchId, out matchRecord)
                    && matchRecord.ParticipantUserIds.Contains(userId))
                {
                    matchSnapshot = CreateMatchSnapshotInLock(matchRecord);
                }
            }

            return matchSnapshot;
        }

        private bool ExpireMatchDeadlinesInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;

            if (PlayerExit.IsUtc(nowUtc))
            {
                hasChanged = ProcessMatchDeadlinesInLock(match, nowUtc);
            }

            return hasChanged;
        }

        private bool ProcessMatchDeadlinesInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = ExpireFirstLinkDeadlineInLock(match, nowUtc);
            hasChanged |= EvaluateCollectiveLossInLock(match, nowUtc);

            if (!match.CollectiveLossDeadlineUtc.HasValue)
            {
                hasChanged |= ExpireDisconnectionGroupsInLock(match, nowUtc);
            }

            hasChanged |= ResumePausedPunishmentInLock(match, nowUtc);
            return hasChanged;
        }

        private bool ExpireFirstLinkDeadlineInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;
            if (match.AwaitingFirstLink.Count != 0 && match.FirstLinkDeadlineUtc <= nowUtc)
            {
                hasChanged |= ExpireGameDeadlinesInLock(match, match.FirstLinkDeadlineUtc);
                foreach (int userId in match.AwaitingFirstLink.ToArray())
                {
                    if (OpenMatchGraceInLock(match, userId, match.FirstLinkDeadlineUtc)
                        || match.Disconnections.ContainsKey(userId) || !HasActiveParticipationInLock(userId))
                    {
                        hasChanged |= match.AwaitingFirstLink.Remove(userId);
                    }
                }
            }

            return hasChanged;
        }

        private bool ExpireDisconnectionGroupsInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;
            IGrouping<DateTime, KeyValuePair<int, PlayerExit>>[] expiredGroups =
                (from disconnection in match.Disconnections
                 where disconnection.Value.EffectiveAtUtc <= nowUtc
                 group disconnection by disconnection.Value.EffectiveAtUtc into expiredGroup
                 orderby expiredGroup.Key
                 select expiredGroup).ToArray();

            bool canAdvance = true;
            foreach (IGrouping<DateTime, KeyValuePair<int, PlayerExit>> expiredGroup in expiredGroups)
            {
                if (canAdvance)
                {
                    hasChanged |= ExpireDisconnectedPlayersInLock(match, expiredGroup);
                    bool hasCollectiveChange = EvaluateCollectiveLossInLock(match, nowUtc);
                    hasChanged |= hasCollectiveChange;
                    canAdvance = !expiredGroup.Any(entry => match.Disconnections.ContainsKey(entry.Key))
                        && !hasCollectiveChange;
                }
            }

            if (canAdvance)
            {
                hasChanged |= ExpireGameDeadlinesInLock(match, nowUtc);
            }

            return hasChanged;
        }

        private bool ExpireDisconnectedPlayersInLock(MatchRecord match,
            IGrouping<DateTime, KeyValuePair<int, PlayerExit>> expiredGroup)
        {
            bool hasChanged = ExpireGameDeadlinesInLock(match, expiredGroup.Key);
            Dictionary<int, PlayerExit> activeExits = new Dictionary<int, PlayerExit>();

            foreach (KeyValuePair<int, PlayerExit> entry in expiredGroup)
            {
                MatchPlayer player = match.MatchState.Players.FirstOrDefault(member => member.PlayerId == entry.Key);

                if (match.MatchState.Phase == RoundPhase.MatchFinished || IsPlayerOutOfPlay(player))
                {
                    hasChanged |= match.Disconnections.Remove(entry.Key);
                }
                else
                {
                    activeExits.Add(entry.Key, entry.Value);
                }
            }

            if (activeExits.Count > EmptyCount && ApplyExpiredExitsInLock(match, activeExits))
            {
                foreach (int userId in activeExits.Keys)
                {
                    match.Disconnections.Remove(userId);

                    _log.WarnFormat(
                        "Se aplicó la salida por desconexión del jugador {0} de la partida {1}. " +
                        "Venció su plazo de recuperación.",
                        userId,
                        match.MatchId);
                }

                hasChanged = true;
            }

            hasChanged |= UpdateKittenClockInLock(match, expiredGroup.Key);

            return hasChanged;
        }

        private static bool IsPlayerOutOfPlay(MatchPlayer player)
        {
            return player != null && !player.IsInPlay;
        }

        private bool ApplyExpiredExitsInLock(MatchRecord match, Dictionary<int, PlayerExit> exits)
        {
            const int SingleExitCount = 1;
            PlayerExitStatus status;
            if (exits.Count == SingleExitCount)
            {
                KeyValuePair<int, PlayerExit> entry = exits.Single();
                status = match.MatchState.RemovePlayer(entry.Key, entry.Value, _pickRandomIndex);
            }
            else
            {
                status = match.MatchState.RemoveSimultaneousPlayers(exits, _pickRandomIndex);
            }

            bool wasApplied = HasExitChangedMatch(status);
            if (wasApplied)
            {
                UpdateChallengeAfterExit(match, status);
                DiscardEndedBlindSlots(match);
            }

            return wasApplied;
        }

        private static bool IsAcceptedSuspension(PunishmentStatus status)
        {
            return IsSuspendedOrNotPending(status) || IsSuspensionAlreadyHandled(status);
        }

        private static PunishmentStatus SuspendPendingPunishment(MatchRecord match, DateTime nowUtc)
        {
            PendingPunishment pendingPunishment = match.MatchState.PendingPunishment;
            PunishmentStatus status = PunishmentStatus.NoPunishmentPending;

            if (pendingPunishment != null)
            {
                status = match.MatchState.SuspendPunishment(pendingPunishment.PunishedPlayerId, nowUtc);
            }

            return status;
        }

        private static bool OpenMatchGraceInLock(MatchRecord match, int userId, DateTime nowUtc)
        {
            bool wasGraceOpened = false;
            bool canOpen = PlayerExit.IsUtc(nowUtc)
                && nowUtc <= DateTime.MaxValue.AddSeconds(-ReconnectGraceSeconds)
                && IsPlayerInUnfinishedMatch(match, userId);

            if (canOpen && PlayerExit.TryCreateDisconnection(
                nowUtc,
                nowUtc.AddSeconds(ReconnectGraceSeconds),
                out PlayerExit exit))
            {
                PunishmentStatus status = SuspendPendingPunishment(match, nowUtc);
                wasGraceOpened = IsAcceptedSuspension(status);

                if (wasGraceOpened)
                {
                    match.Disconnections.Add(userId, exit);
                    UpdateKittenClockInLock(match, nowUtc);

                    _log.WarnFormat(
                        "Se abrió un plazo de recuperación de {0} segundos " +
                        "para el jugador {1} en la partida {2}.",
                        ReconnectGraceSeconds,
                        userId,
                        match.MatchId);
                }
            }

            return wasGraceOpened;
        }

        private static bool UpdateKittenClockInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;

            if (match.Kitten != null && match.MatchState.Phase != RoundPhase.MatchFinished)
            {
                bool isPaused = match.AwaitingFirstLink.Count != 0 || match.Disconnections.Count != 0;
                hasChanged = match.Kitten.SetPaused(isPaused, nowUtc);
            }

            return hasChanged;
        }

        private static void DiscardEndedBlindSlots(MatchRecord matchRecord)
        {
            if (matchRecord.MatchState.PendingPunishment == null)
            {
                matchRecord.BlindSlotOrder = null;
            }
        }

        private static bool HasExitChangedMatch(PlayerExitStatus exitStatus)
        {
            bool hasChanged = IsRoundRestartedOrMatchFinished(exitStatus) || IsPunishmentClosed(exitStatus)
                || exitStatus == PlayerExitStatus.ExitRecorded;

            return hasChanged;
        }

        private static void UpdateChallengeAfterExit(MatchRecord matchRecord, PlayerExitStatus exitStatus)
        {
            MatchChallengeRecord challenge = matchRecord.LastChallenge;
            bool hasRoundEnded = exitStatus == PlayerExitStatus.RoundRestarted
                || exitStatus == PlayerExitStatus.MatchFinished;

            if (challenge != null)
            {
                if (challenge.ChallengeStatus == MatchChallengeStatus.InProgress && hasRoundEnded)
                {
                    matchRecord.LastChallenge = null;
                }
                else if (challenge.PunishmentResolution == MatchPunishmentResolution.Pending)
                {
                    ResolvePendingPunishmentAfterExit(challenge, exitStatus);
                }
            }
        }

        private static void ResolvePendingPunishmentAfterExit(
            MatchChallengeRecord challenge,
            PlayerExitStatus exitStatus)
        {
            if (exitStatus == PlayerExitStatus.PunishmentResolvedAtRandom)
            {
                challenge.ResolvePunishment(MatchPunishmentResolution.ChosenAtRandom);
            }
            else if (exitStatus == PlayerExitStatus.PunishmentCancelled
                || exitStatus == PlayerExitStatus.MatchFinished)
            {
                challenge.ResolvePunishment(MatchPunishmentResolution.Cancelled);
            }
        }

        private static MatchSnapshot CreateMatchSnapshotInLock(MatchRecord matchRecord)
        {
            MatchState matchState = matchRecord.MatchState;
            MatchSnapshot matchSnapshot = new MatchSnapshot(
                matchRecord.MatchId,
                matchRecord.RoomId,
                matchRecord.ParticipantUserIds,
                matchState.ModeRules.CardsPerPlayerCount,
                matchState.RoundNumber,
                matchState.Phase,
                matchState.PlayerInTurn.PlayerId,
                matchRecord.GuestUserIds);

            return matchSnapshot;
        }

        private void ReleaseMatchOfRemovedRoomInLock(LobbyStartState removedStart)
        {
            if (removedStart.MatchId.HasValue)
            {
                MatchRecord matchRecord;

                if (_matchesById.TryGetValue(removedStart.MatchId.Value, out matchRecord))
                {
                    QueueMatchFinalizationInLock(matchRecord, true);
                    _matchesById.Remove(removedStart.MatchId.Value);
                }
            }
        }

        private MatchRecord FindRecoverableMatchInLock(int userId)
        {
            MatchRecord recoverableMatch = null;

            if (TryFindMatchOfRoomMemberInLock(userId, out MatchRecord match))
            {
                bool hasRecoverablePlayer = (from player in match.MatchState.Players
                                             where player.PlayerId == userId && !player.HasLeftMatch
                                             select player).Any();
                if (hasRecoverablePlayer)
                {
                    recoverableMatch = match;
                }
            }

            return recoverableMatch;
        }

        private bool HasActiveParticipationInLock(int userId)
        {
            bool hasActiveParticipation = TryFindMatchOfRoomMemberInLock(userId, out MatchRecord match)
                && match.MatchState.Phase != RoundPhase.MatchFinished
                && HasPlayerInPlay(match, userId);

            return hasActiveParticipation;
        }

        private static bool HasPlayerInPlay(MatchRecord match, int userId)
        {
            bool hasPlayerInPlay = (from player in match.MatchState.Players
                where player.PlayerId == userId && player.IsInPlay
                select player).Any();

            return hasPlayerInPlay;
        }

        private bool ExpireGameDeadlinesInLock(MatchRecord matchRecord, DateTime nowUtc)
        {
            PunishmentStatus punishmentStatus = matchRecord.MatchState.ExpirePunishment(nowUtc, _pickRandomIndex);
            bool wasExpired = punishmentStatus == PunishmentStatus.CardRemoved;

            if (wasExpired && matchRecord.LastChallenge != null)
            {
                matchRecord.LastChallenge.ResolvePunishment(MatchPunishmentResolution.ChosenAtRandom);
            }

            if (matchRecord.Kitten != null && matchRecord.Kitten.Expire(nowUtc))
            {
                wasExpired = true;
            }

            DiscardEndedBlindSlots(matchRecord);

            return wasExpired;
        }

        private MatchDelivery ApplyImmediateMatchExitInLock(
            int userId, Guid matchId, PlayerExit playerExit)
        {
            IReadOnlyList<MatchViewDelivery> viewDeliveries = _noMatchViewDeliveries;
            MatchDelivery delivery = MatchDelivery.CreateRejected(ErrorKeys.Common.Unexpected);
            MatchRecord matchRecord;

            if (_matchesById.TryGetValue(matchId, out matchRecord))
            {
                DateTime nowUtc = playerExit.EffectiveAtUtc;
                bool hasChanged = ExpireMatchDeadlinesInLock(matchRecord, nowUtc);
                PlayerExitStatus exitStatus = RemoveLeavingPlayerInLock(matchRecord, userId, playerExit);
                bool canLeave = HasExitChangedMatch(exitStatus) || IsPlayerAlreadyGone(exitStatus)
                    || exitStatus == PlayerExitStatus.MatchAlreadyFinished;

                if (canLeave)
                {
                    RemoveMatchChannelOfUserInLock(userId);
                    hasChanged |= matchRecord.AwaitingFirstLink.Remove(userId);
                    hasChanged |= matchRecord.Disconnections.Remove(userId);
                    hasChanged |= UpdateKittenClockInLock(matchRecord, nowUtc);
                    hasChanged |= HasExitChangedMatch(exitStatus);
                    UpdateChallengeAfterExit(matchRecord, exitStatus);
                    DiscardEndedBlindSlots(matchRecord);
                    hasChanged |= ResumePausedPunishmentInLock(matchRecord, nowUtc);
                }

                if (hasChanged)
                {
                    matchRecord.Version++;
                    viewDeliveries = CreateViewDeliveriesInLock(matchRecord);
                }
                if (canLeave)
                {
                    delivery = MatchDelivery.CreateAccepted(viewDeliveries);
                }
                else
                {
                    delivery = MatchDelivery.CreateRejected(ErrorKeys.Common.Unexpected, viewDeliveries);
                }
            }

            return delivery;
        }

        private MatchRecord CreateMatchRecordInLock(PendingMatchStart start, int roomId, DateTime nowUtc)
        {
            MatchState matchState = start.MatchState;
            IReadOnlyList<int> participantUserIds = matchState.Players
                .Select(player => player.PlayerId).ToList().AsReadOnly();
            IReadOnlyList<int> guestUserIds = participantUserIds
                .Where(GuestIdentity.IsGuestUserId)
                .ToList()
                .AsReadOnly();
            Dictionary<int, string> nicknamesByUserId = new Dictionary<int, string>();
            Dictionary<int, string> avatarKeysByUserId = new Dictionary<int, string>();

            foreach (int userId in participantUserIds)
            {
                PlayerSession playerSession = _sessionsByToken[_tokensByUserId[userId]];
                nicknamesByUserId.Add(userId, playerSession.Nickname);
                avatarKeysByUserId.Add(userId, playerSession.AvatarKey);
            }

            MatchRecord matchRecord = new MatchRecord(
                start.GameRegistration.MatchId,
                roomId,
                matchState,
                participantUserIds,
                matchState.ModeRules.CardsPerPlayerCount,
                nicknamesByUserId,
                avatarKeysByUserId,
                guestUserIds,
                nowUtc);

            return matchRecord;
        }

        private sealed class MatchRecord
        {
            public MatchRecord(
                Guid matchId,
                int roomId,
                MatchState matchState,
                IReadOnlyList<int> participantUserIds,
                int cardsPerPlayerCount,
                IReadOnlyDictionary<int, string> participantNicknames,
                IReadOnlyDictionary<int, string> participantAvatarKeys,
                IReadOnlyList<int> guestUserIds,
                DateTime nowUtc)
            {
                MatchId = matchId;
                RoomId = roomId;
                MatchState = matchState;
                ParticipantUserIds = participantUserIds;
                CardsPerPlayerCount = cardsPerPlayerCount;
                ParticipantNicknames = participantNicknames;
                ParticipantAvatarKeys = participantAvatarKeys;
                GuestUserIds = guestUserIds;
                Version = InitialMatchVersion;
                FirstLinkDeadlineUtc = nowUtc.AddSeconds(FirstMatchLinkSeconds);
                AwaitingFirstLink = new HashSet<int>(participantUserIds);

                if (matchState.ModeRules.CanGrantExtraLife)
                {
                    Kitten = new FugitiveKittenState(nowUtc);
                }
            }

            public Guid MatchId { get; }

            public int RoomId { get; }

            public MatchState MatchState { get; }

            public IReadOnlyList<int> ParticipantUserIds { get; }

            public int CardsPerPlayerCount { get; }

            public IReadOnlyDictionary<int, string> ParticipantNicknames { get; }

            public IReadOnlyDictionary<int, string> ParticipantAvatarKeys { get; }

            public IReadOnlyList<int> GuestUserIds { get; }

            public FugitiveKittenState Kitten { get; }

            public Dictionary<int, PlayerExit> Disconnections { get; } = new Dictionary<int, PlayerExit>();

            public DateTime FirstLinkDeadlineUtc { get; }

            public bool HasReportedCancellationRejection { get; set; }

            public DateTime? CollectiveLossDeadlineUtc { get; set; }

            public HashSet<int> AwaitingFirstLink { get; }

            public HashSet<int> LinkedUserIds { get; } = new HashSet<int>();

            public int Version { get; set; }

            public bool HasQueuedFinalization { get; set; }

            public MatchChallengeRecord LastChallenge { get; set; }

            public int[] BlindSlotOrder { get; set; }
        }

        private static bool IsSuspendedOrNotPending(PunishmentStatus status)
        {
            return status == PunishmentStatus.Suspended || status == PunishmentStatus.NoPunishmentPending;
        }

        private static bool IsSuspensionAlreadyHandled(PunishmentStatus status)
        {
            return status == PunishmentStatus.PunishmentSuspended || status == PunishmentStatus.DeadlineExpired;
        }

        private static bool IsPlayerInUnfinishedMatch(MatchRecord match, int userId)
        {
            return match.MatchState.Phase != RoundPhase.MatchFinished && IsPlayerInPlayWithoutExit(match, userId);
        }

        private static bool IsPlayerInPlayWithoutExit(MatchRecord match, int userId)
        {
            return !match.Disconnections.ContainsKey(userId)
                && match.MatchState.Players.Any(player => player.PlayerId == userId && player.IsInPlay);
        }

        private static bool IsRoundRestartedOrMatchFinished(PlayerExitStatus exitStatus)
        {
            return exitStatus == PlayerExitStatus.RoundRestarted || exitStatus == PlayerExitStatus.MatchFinished;
        }

        private static bool IsPunishmentClosed(PlayerExitStatus exitStatus)
        {
            return exitStatus == PlayerExitStatus.PunishmentCancelled
                || exitStatus == PlayerExitStatus.PunishmentResolvedAtRandom;
        }

        private static bool IsPlayerAlreadyGone(PlayerExitStatus exitStatus)
        {
            return exitStatus == PlayerExitStatus.EliminatedPlayerLeft
                || exitStatus == PlayerExitStatus.PlayerAlreadyLeft;
        }
    }
}