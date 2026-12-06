using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Domain.Authorization;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry : IMatchStartRegistry
    {
        private const int MinimumPersistedGameId = 1;
        private readonly Dictionary<int, PendingMatchStart> _pendingMatchStartsByRoomId =
            new Dictionary<int, PendingMatchStart>();
        private readonly HashSet<Guid> _cancelledMatchIds = new HashSet<Guid>();

        public MatchStartPreparation PrepareMatchStart(SessionChannelCaller caller, int roomId, long countdownId)
        {
            MatchStartPreparation matchStartPreparation;

            lock (_sessionsLock)
            {
                PlayerSession playerSession;
                LobbyChangeStatus lobbyChangeStatus = ValidateLobbyCallerInLock(caller, roomId, out playerSession);

                if (lobbyChangeStatus == LobbyChangeStatus.Applied)
                {
                    matchStartPreparation = PrepareMatchStartInLock(playerSession.UserId, roomId, countdownId);
                }
                else
                {
                    matchStartPreparation = new MatchStartPreparation(CreateRejectedWithoutUser(
                        lobbyChangeStatus), null);
                }
            }

            return matchStartPreparation;
        }

        public LobbyMembershipChange CompleteMatchStart(
            SessionChannelCaller caller, MatchStartPreparation matchStartPreparation,
            GameRegistrationResult gameRegistrationResult)
        {
            LobbyMembershipChange lobbyMemberChange;

            lock (_sessionsLock)
            {
                lobbyMemberChange = CompleteMatchStartInLock(caller, matchStartPreparation, gameRegistrationResult);
            }

            return lobbyMemberChange;
        }

        public IReadOnlyList<Guid> FindCancelledMatchIds()
        {
            IReadOnlyList<Guid> cancelledMatchIds;

            lock (_sessionsLock)
            {
                cancelledMatchIds = new List<Guid>(_cancelledMatchIds).AsReadOnly();
            }

            return cancelledMatchIds;
        }

        public void ConfirmCancelledMatch(Guid matchId)
        {
            lock (_sessionsLock)
            {
                _cancelledMatchIds.Remove(matchId);
            }
        }

        private MatchStartPreparation PrepareMatchStartInLock(int userId, int roomId, long countdownId)
        {
            GameRegistration gameRegistration = null;
            LobbyMembershipChange lobbyMembershipChange = CopyCurrentMatchStartInLock(userId, roomId);
            DateTime nowUtc = _readUtcNow();

            if (!CanStartMatchClock(nowUtc))
            {
                lobbyMembershipChange = LobbyMembershipChange.CreateRejected(LobbyChangeStatus.DataFailure, userId);
            }
            else if (CanAuthorizeMatchStartInLock(roomId, countdownId, nowUtc))
            {
                PendingMatchStart pendingMatchStart;

                bool hasReservation = _pendingMatchStartsByRoomId.TryGetValue(roomId, out pendingMatchStart)
                    || TryReserveMatchStartInLock(roomId, nowUtc, out pendingMatchStart);

                if (!hasReservation || pendingMatchStart.HasDefinitiveRejection)
                {
                    lobbyMembershipChange = LobbyMembershipChange.CreateRejected(
                        LobbyChangeStatus.MatchStartPersistenceFailed, userId);
                }
                else
                {
                    gameRegistration = pendingMatchStart.GameRegistration;
                }
            }

            MatchStartPreparation matchStartPreparation = new MatchStartPreparation(
                lobbyMembershipChange, gameRegistration);

            return matchStartPreparation;
        }

        private static bool CanStartMatchClock(DateTime nowUtc)
        {
            bool isBeforeLinkWindowLimit =
                nowUtc <= DateTime.MaxValue.AddSeconds(-FirstMatchLinkSeconds - ReconnectGraceSeconds);

            return PlayerExit.IsUtc(nowUtc) && isBeforeLinkWindowLimit
                && nowUtc <= DateTime.MaxValue.AddMilliseconds(-FugitiveKittenRoute.WindowMilliseconds);
        }

        private bool TryReserveMatchStartInLock(int roomId, DateTime nowUtc, out PendingMatchStart reservation)
        {
            reservation = null;
            int cardsPerPlayer = _startsByRoomId[roomId].CardsPerPlayerCount;
            int[] playerIds = _membersByRoomId[roomId].Select(member => member.UserId).ToArray();
            MatchState match = null;
            bool canReserve = MatchModeRules.TryCreateFromCardsPerPlayerCount(cardsPerPlayer, out MatchModeRules rules)
                && MatchState.TryCreate(rules, playerIds, out match);
            if (canReserve)
            {
                reservation = new PendingMatchStart(CreateRegistrationInLock(roomId, nowUtc), match);
                _pendingMatchStartsByRoomId.Add(roomId, reservation);
            }

            return canReserve;
        }

        private GameRegistration CreateRegistrationInLock(int roomId, DateTime nowUtc)
        {
            LobbyStartState startState = _startsByRoomId[roomId];
            List<int> registeredUserIds = new List<int>();

            foreach (LobbyMember member in _membersByRoomId[roomId])
            {
                if (!GuestIdentity.IsGuestUserId(member.UserId))
                {
                    registeredUserIds.Add(member.UserId);
                }
            }

            GameRegistration gameRegistration = new GameRegistration
            {
                MatchId = Guid.NewGuid(),
                LobbyOpenedAtUtc = startState.LobbyOpenedAtUtc,
                StartedAtUtc = nowUtc,
                CardsPerPlayerCount = startState.CardsPerPlayerCount,
                RegisteredUserIds = registeredUserIds.AsReadOnly()
            };

            return gameRegistration;
        }

        private static bool IsCompletablePreparation(MatchStartPreparation preparation)
        {
            bool isComplete = preparation != null && preparation.GameRegistration != null;
            if (isComplete)
            {
                LobbyMembershipChange membership = preparation.LobbyMembershipChange;
                bool isApplied = membership != null && membership.Status == LobbyChangeStatus.Applied;
                isComplete = isApplied && membership.Room != null;
            }

            return isComplete;
        }

        private LobbyMembershipChange CompleteMatchStartInLock(
            SessionChannelCaller caller, MatchStartPreparation matchStartPreparation,
            GameRegistrationResult gameRegistrationResult)
        {
            LobbyMembershipChange lobbyMembershipChange = CreateRejectedWithoutUser(LobbyChangeStatus.NotAuthorized);

            if (IsCompletablePreparation(matchStartPreparation))
            {
                int roomId = matchStartPreparation.LobbyMembershipChange.RoomId;
                PlayerSession playerSession;
                LobbyChangeStatus lobbyChangeStatus = ValidateLobbyCallerInLock(caller, roomId, out playerSession);
                PendingMatchStart pendingMatchStart;
                bool isCurrentReservation = _pendingMatchStartsByRoomId.TryGetValue(roomId, out pendingMatchStart)
                    && ReferenceEquals(pendingMatchStart.GameRegistration, matchStartPreparation.GameRegistration);
                GameRegistrationStatus registrationStatus = ResolveRegistrationStatus(gameRegistrationResult);

                bool canApplyRegistration = false;

                if (isCurrentReservation)
                {
                    bool canPublish = lobbyChangeStatus == LobbyChangeStatus.Applied
                        && CanAuthorizeMatchStartInLock(
                            roomId,
                            matchStartPreparation.LobbyMembershipChange.Room.Start.CountdownId,
                            _readUtcNow());

                    if (canPublish)
                    {
                        canApplyRegistration = !pendingMatchStart.HasDefinitiveRejection;
                    }
                    else
                    {
                        InvalidatePendingMatchStartInLock(roomId);
                    }
                }

                if (canApplyRegistration)
                {
                    lobbyMembershipChange = ApplyRegistrationResultInLock(
                        playerSession.UserId, roomId, registrationStatus);
                }
                else if (lobbyChangeStatus == LobbyChangeStatus.Applied)
                {
                    lobbyMembershipChange = CopyCurrentMatchStartInLock(playerSession.UserId, roomId);
                }
                else
                {
                    lobbyMembershipChange = CreateRejectedWithoutUser(lobbyChangeStatus);
                }

                if (registrationStatus == GameRegistrationStatus.RegistrationConflict)
                {
                    _cancelledMatchIds.Remove(matchStartPreparation.GameRegistration.MatchId);
                }
            }

            return lobbyMembershipChange;
        }

        private LobbyMembershipChange ApplyRegistrationResultInLock(
            int userId, int roomId, GameRegistrationStatus gameRegistrationStatus)
        {
            LobbyMembershipChange lobbyMembershipChange;
            PendingMatchStart pendingMatchStart = _pendingMatchStartsByRoomId[roomId];

            if (gameRegistrationStatus == GameRegistrationStatus.Created
                || gameRegistrationStatus == GameRegistrationStatus.AlreadyRegistered)
            {
                DateTime publicationTimeUtc = _readUtcNow();
                if (CanStartMatchClock(publicationTimeUtc))
                {
                    MatchRecord record = CreateMatchRecordInLock(pendingMatchStart, roomId, publicationTimeUtc);
                    lobbyMembershipChange = PublishRegisteredMatchInLock(userId, pendingMatchStart, record);
                    _pendingMatchStartsByRoomId.Remove(roomId);
                }
                else
                {
                    InvalidatePendingMatchStartInLock(roomId);
                    lobbyMembershipChange = LobbyMembershipChange.CreateRejected(LobbyChangeStatus.DataFailure, userId);
                }
            }
            else if (gameRegistrationStatus == GameRegistrationStatus.DataFailure)
            {
                lobbyMembershipChange = CopyCurrentMatchStartInLock(userId, roomId);
            }
            else
            {
                pendingMatchStart.HasDefinitiveRejection = true;
                lobbyMembershipChange = LobbyMembershipChange.CreateRejected(
                    LobbyChangeStatus.MatchStartPersistenceFailed,
                    userId);
            }

            return lobbyMembershipChange;
        }

        private LobbyMembershipChange PublishRegisteredMatchInLock(
            int userId,
            PendingMatchStart reservation,
            MatchRecord matchRecord)
        {
            int roomId = matchRecord.RoomId;
            LobbyStartState startState = _startsByRoomId[roomId];
            List<LobbyMember> members = _membersByRoomId[roomId];
            GameRegistration gameRegistration = reservation.GameRegistration;
            LobbyStartState authorizedStart = CreateAuthorizedStart(
                startState, gameRegistration.MatchId, gameRegistration.StartedAtUtc);
            LobbyMembershipChange lobbyMembershipChange = LobbyMembershipChange.CreateApplied(
                userId,
                new LobbyRoomUpdate(roomId, CreateRoomSnapshot(roomId, members, authorizedStart), CopyCallbacks(
                    members)));

            _matchesById[gameRegistration.MatchId] = matchRecord;
            _startsByRoomId[roomId] = authorizedStart;

            return lobbyMembershipChange;
        }

        private LobbyMembershipChange CopyCurrentMatchStartInLock(int userId, int roomId)
        {
            LobbyMembershipChange lobbyMembershipChange = LobbyMembershipChange.CreateApplied(
                userId,
                new LobbyRoomUpdate(roomId, CreateRoomSnapshot(roomId, _membersByRoomId[roomId])));

            return lobbyMembershipChange;
        }

        private void InvalidatePendingMatchStartInLock(int roomId)
        {
            PendingMatchStart pendingMatchStart;

            if (_pendingMatchStartsByRoomId.TryGetValue(roomId, out pendingMatchStart))
            {
                _pendingMatchStartsByRoomId.Remove(roomId);

                if (!pendingMatchStart.HasDefinitiveRejection)
                {
                    _cancelledMatchIds.Add(pendingMatchStart.GameRegistration.MatchId);
                }
            }
        }

        private static GameRegistrationStatus ResolveRegistrationStatus(GameRegistrationResult gameRegistrationResult)
        {
            GameRegistrationStatus gameRegistrationStatus = GameRegistrationStatus.DataFailure;

            if (gameRegistrationResult != null
                && Enum.IsDefined(typeof(GameRegistrationStatus), gameRegistrationResult.GameRegistrationStatus))
            {
                gameRegistrationStatus = gameRegistrationResult.GameRegistrationStatus;

                bool wasRegistered = gameRegistrationStatus == GameRegistrationStatus.Created
                    || gameRegistrationStatus == GameRegistrationStatus.AlreadyRegistered;

                if (wasRegistered
                    && gameRegistrationResult.GameId < MinimumPersistedGameId)
                {
                    gameRegistrationStatus = GameRegistrationStatus.DataFailure;
                }
            }

            return gameRegistrationStatus;
        }

        private sealed class PendingMatchStart
        {
            internal PendingMatchStart(GameRegistration gameRegistration, MatchState matchState)
            {
                GameRegistration = gameRegistration;
                MatchState = matchState;
            }

            internal GameRegistration GameRegistration { get; }
            internal MatchState MatchState { get; }
            internal bool HasDefinitiveRejection { get; set; }
        }
    }
}