using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Engine;
using TLMG.Services.Helpers;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry : ISessionRegistry, IMatchRegistry, ILobbyRegistry, IChatRegistry,
        IFriendsChannelRegistry, IRoomInvitationRegistry
    {

        private const int MinimumRandomIndex = 0;
        private const int InvalidRandomIndex = -1;
        private static readonly ILog _log = LogManager.GetLogger(typeof(SessionRegistry));

        private readonly object _sessionsLock = new object();
        private readonly Func<DateTime> _readUtcNow;
        private readonly Func<int, int> _pickRandomIndex;
        private readonly Func<int, int> _randomIndexProvider;
        private readonly Random _fallbackRandom = new Random();
        private readonly Dictionary<string, PlayerSession> _sessionsByToken =
            new Dictionary<string, PlayerSession>();
        private readonly Dictionary<int, string> _tokensByUserId = new Dictionary<int, string>();

        public SessionRegistry() : this(ReadSystemUtcNow)
        {
        }

        internal SessionRegistry(Func<DateTime> readUtcNow) : this(readUtcNow, new Random().Next)
        {
        }

        internal SessionRegistry(Func<DateTime> readUtcNow, Func<int, int> pickRandomIndex)
        {
            _readUtcNow = readUtcNow;
            _randomIndexProvider = pickRandomIndex;
            _pickRandomIndex = PickValidatedRandomIndex;
        }

        public bool TryStartRegisteredSession(PlayerSession newSession, out string sessionToken,
            out SessionEnd replacedSession)
        {
            bool wasStarted = false;
            sessionToken = null;
            replacedSession = null;

            lock (_sessionsLock)
            {
                DateTime nowUtc = _readUtcNow();
                if (HasRegisteredIdentity(newSession) && PlayerExit.IsUtc(nowUtc))
                {
                    string candidateToken = SessionTokenHelper.GenerateSessionToken();
                    if (!_sessionsByToken.ContainsKey(candidateToken)
                        && TryPrepareReplacementInLock(newSession.UserId, nowUtc, out replacedSession))
                    {
                        newSession.LastActivityUtc = nowUtc;
                        _sessionsByToken.Add(candidateToken, newSession);
                        _tokensByUserId[newSession.UserId] = candidateToken;
                        sessionToken = candidateToken;
                        wasStarted = true;
                    }
                }
            }

            if (replacedSession != null)
            {
                _log.InfoFormat("La sesión anterior del jugador {0} fue reemplazada por un nuevo inicio.",
                    newSession.UserId);
                LogDepartureOfEndedSession(replacedSession);
            }

            if (wasStarted)
            {
                _log.InfoFormat("Sesión iniciada para el jugador {0}.", newSession.UserId);
            }

            return wasStarted;
        }

        public bool TryFindSessionByToken(string sessionToken, out PlayerSession playerSession)
        {
            bool wasFound = false;
            playerSession = null;

            if (!string.IsNullOrEmpty(sessionToken))
            {
                lock (_sessionsLock)
                {
                    wasFound = _sessionsByToken.TryGetValue(sessionToken, out playerSession);

                    if (wasFound)
                    {
                        playerSession.LastActivityUtc = _readUtcNow();
                    }
                }
            }

            return wasFound;
        }

        public bool EndSession(string sessionToken, out SessionEnd sessionEnd)
        {
            bool wasEnded = EndSession(sessionToken, false, out sessionEnd) == SessionEndStatus.Ended;

            return wasEnded;
        }

        public bool TryLogOut(string sessionToken, out SessionEnd sessionEnd, out bool hasActiveParticipation)
        {
            SessionEndStatus status = EndSession(sessionToken, true, out sessionEnd);
            hasActiveParticipation = status == SessionEndStatus.ActiveParticipationProtected;
            bool wasEnded = status == SessionEndStatus.Ended;

            return wasEnded;
        }

        private static void LogDepartureOfEndedSession(SessionEnd sessionEnd)
        {
            LobbyMembershipChange roomDeparture = sessionEnd.RoomDeparture;

            if (roomDeparture.RoomId != LobbyMembershipChange.NoRoomId)
            {
                _log.InfoFormat(
                    "El jugador {0} salió de la sala {1} por la causa {2}.",
                    sessionEnd.UserId,
                    roomDeparture.RoomId,
                    roomDeparture.ExitCause);
                SessionNotificationHelper.LogMatchLeftUntouched(roomDeparture);
            }
        }

        private static DateTime ReadSystemUtcNow()
        {
            return DateTime.UtcNow;
        }

        private SessionEndStatus EndSession(
            string sessionToken, bool isParticipationProtected, out SessionEnd sessionEnd)
        {
            SessionEndStatus status = SessionEndStatus.InvalidSession;
            sessionEnd = null;

            if (!string.IsNullOrEmpty(sessionToken))
            {
                lock (_sessionsLock)
                {
                    PlayerSession endedSession;

                    if (_sessionsByToken.TryGetValue(sessionToken, out endedSession))
                    {
                        if (isParticipationProtected && HasActiveParticipationInLock(endedSession.UserId))
                        {
                            status = SessionEndStatus.ActiveParticipationProtected;
                        }
                        else
                        {
                            sessionEnd = EndSessionInLock(endedSession, RoomExitCause.SessionEnded);
                            status = SessionEndStatus.Ended;
                        }
                    }
                }
            }

            if (status == SessionEndStatus.Ended)
            {
                _log.InfoFormat("Sesión cerrada para el jugador {0}.", sessionEnd.UserId);
                LogDepartureOfEndedSession(sessionEnd);
            }

            return status;
        }

        private bool TryFindMatchOfRoomMemberInLock(int userId, out MatchRecord match)
        {
            match = null;
            return _roomIdsByUserId.TryGetValue(userId, out int roomId)
                && _startsByRoomId[roomId].MatchId is Guid matchId
                && _matchesById.TryGetValue(matchId, out match);
        }

        private bool TryPreserveMatchOnReplacementInLock(
            PlayerSession previous,
            DateTime nowUtc,
            out SessionEnd replacedSession)
        {
            bool canReplace = true;
            replacedSession = null;
            IReadOnlyList<MatchViewDelivery> matchViews = _noMatchViewDeliveries;
            int userId = previous.UserId;

            if (TryFindMatchOfRoomMemberInLock(userId, out MatchRecord match))
            {
                bool hasStateChanged = ExpireMatchDeadlinesInLock(match, nowUtc);

                bool isRecoverable = FindRecoverableMatchInLock(userId) != null;
                if (isRecoverable && _matchChannelsByUserId.ContainsKey(userId))
                {
                    bool wasAwaitingReturn = IsAwaitingReturnInLock(match, userId);
                    canReplace = TryDetachMatchLinkInLock(match, userId, nowUtc);
                    hasStateChanged |= !wasAwaitingReturn && IsAwaitingReturnInLock(match, userId);
                    hasStateChanged |= EvaluateCollectiveLossInLock(match, nowUtc);
                }

                if (hasStateChanged)
                {
                    match.Version++;
                    matchViews = CreateViewDeliveriesInLock(match);
                }

                if (isRecoverable && canReplace)
                {
                    RemoveChatChannelOfUserInLock(userId);
                    DetachStartedLobbyChannelInLock(userId);
                    IReadOnlyList<IFriendsManagerCallback> recipients = FindPresenceRecipientsOfUser(userId);
                    _friendsChannelsByUserId.TryGetValue(userId, out FriendsChannel friendsChannel);
                    RemoveFriendsChannelOfUser(userId);
                    RemoveInvitationsOfUser(userId);
                    _authorizedRoomIdsByUserId.Remove(userId);
                    _sessionsByToken.Remove(_tokensByUserId[userId]);
                    replacedSession = new SessionEnd(previous,
                        LobbyMembershipChange.CreateRejected(LobbyChangeStatus.NotInRoom, userId),
                        FindCallbackOfChannel(friendsChannel), recipients);
                }
            }

            if (canReplace)
            {
                if (replacedSession == null)
                {
                    replacedSession = EndSessionInLock(previous, RoomExitCause.SessionReplaced, nowUtc);
                }
                replacedSession.MatchViews = matchViews;
            }

            return canReplace;
        }

        private SessionEnd EndSessionInLock(
            PlayerSession endedSession,
            RoomExitCause exitCause,
            DateTime? operationTimeUtc = null)
        {
            _sessionsByToken.Remove(_tokensByUserId[endedSession.UserId]);
            _tokensByUserId.Remove(endedSession.UserId);
            SessionEnd sessionEnd = RemoveSessionStateOfUser(
                endedSession,
                exitCause,
                operationTimeUtc ?? _readUtcNow());

            if (GuestIdentity.IsGuestUserId(endedSession.UserId))
            {
                RemoveGuestFriendshipsOfUserInLock(endedSession.UserId);
            }

            return sessionEnd;
        }

        private enum SessionEndStatus
        {
            InvalidSession,
            ActiveParticipationProtected,
            Ended
        }

        private static bool HasNamedUser(PlayerSession session)
        {
            return session.UserId > LobbyMembershipChange.NoUserId && !string.IsNullOrWhiteSpace(session.Nickname);
        }

        private int PickValidatedRandomIndex(int exclusiveUpperBound)
        {
            int randomIndex = InvalidRandomIndex;

            if (exclusiveUpperBound > MinimumRandomIndex)
            {
                if (_randomIndexProvider != null)
                {
                    randomIndex = _randomIndexProvider(exclusiveUpperBound);
                }

                if (randomIndex < MinimumRandomIndex || randomIndex >= exclusiveUpperBound)
                {
                    _log.ErrorFormat("El generador devolvió el índice {0} fuera del rango [0, {1}). "
                        + "Se utilizará el generador aleatorio de respaldo.", randomIndex, exclusiveUpperBound);
                    randomIndex = _fallbackRandom.Next(exclusiveUpperBound);
                }
            }
            else
            {
                _log.ErrorFormat("No se puede seleccionar un índice aleatorio con {0} opciones.",
                    exclusiveUpperBound);
            }

            return randomIndex;
        }

        private bool TryPrepareReplacementInLock(int userId, DateTime nowUtc, out SessionEnd replacedSession)
        {
            bool canRegister = true;
            replacedSession = null;
            if (_tokensByUserId.TryGetValue(userId, out string previousToken))
            {
                bool isGraceNeeded = _matchChannelsByUserId.ContainsKey(userId) && HasActiveParticipationInLock(userId);
                bool canPreserve = !isGraceNeeded || nowUtc <= DateTime.MaxValue.AddSeconds(-ReconnectGraceSeconds);
                PlayerSession previous = _sessionsByToken[previousToken];
                canRegister = canPreserve && TryPreserveMatchOnReplacementInLock(previous, nowUtc, out replacedSession);
            }

            return canRegister;
        }

        private static bool HasRegisteredIdentity(PlayerSession session)
        {
            return session != null && session.IsRegistered && HasNamedUser(session);
        }
    }
}