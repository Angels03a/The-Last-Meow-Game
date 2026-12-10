using System;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class SessionLifecycle
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(SessionLifecycle));
        private readonly object _eventSender;
        private readonly SessionState _sessionState;
        private readonly RoomInvitationConnection _invitations;
        private readonly LobbyRoomState _lobbyRoomState;
        private readonly ModerationChannel _moderationChannel;
        private readonly HeartbeatSupervisor _heartbeatSupervisor;
        private readonly RecoveryCoordinator _recoveryCoordinator;
        private readonly FriendsChannel _friendsChannel;
        private readonly LobbyChannel _lobbyChannel;
        private readonly FriendsSubscription _friendsSubscription;
        private readonly FriendsState _friendsState;
        private readonly LobbyLifecycle _lobbyLifecycle;
        private readonly MatchRecovery _matchRecovery;
        private const string GuestInvalidSessionKey = "Common_GuestInvalidSessionError";

        private const string GuestConnectionLostKey = "Common_GuestConnectionLostError";

        private const string GuestRecoveryStoppedKey = "Recovery_GuestStoppedByUser";
        private const string GuestServerFaultKey = "Recovery_GuestServerFaultExhausted";

        internal SessionLifecycle(object eventSender, SessionState sessionState, RoomInvitationConnection invitations,
            LobbyRoomState lobbyRoomState, ModerationChannel moderationChannel, HeartbeatSupervisor heartbeatSupervisor,
            RecoveryCoordinator recoveryCoordinator, FriendsChannel friendsChannel, LobbyChannel lobbyChannel,
            FriendsSubscription friendsSubscription, FriendsState friendsState, LobbyLifecycle lobbyLifecycle,
            MatchRecovery matchRecovery)
        {
            _eventSender = eventSender;
            _sessionState = sessionState;
            _invitations = invitations;
            _lobbyRoomState = lobbyRoomState;
            _moderationChannel = moderationChannel;
            _heartbeatSupervisor = heartbeatSupervisor;
            _recoveryCoordinator = recoveryCoordinator;
            _friendsChannel = friendsChannel;
            _lobbyChannel = lobbyChannel;
            _friendsSubscription = friendsSubscription;
            _friendsState = friendsState;
            _lobbyLifecycle = lobbyLifecycle;
            _matchRecovery = matchRecovery;
        }

        internal event EventHandler<ServerEventArgs<string>> ConnectionLost;

        internal bool StartRegisteredSession(SessionAuthentication operationLogInResult)
        {
            bool wasRegisterSessionStarted = false;

            if (_sessionState.TryStart(operationLogInResult, Disconnect))
            {
                _matchRecovery.Request();
                _matchRecovery.Discover(isEndNotificationRequested: false);
                if (_sessionState.HasSession)
                {
                    _heartbeatSupervisor.Start();
                    wasRegisterSessionStarted = true;
                }
            }
            else
            {
                _log.Warn("Se ignoró un resultado de inicio de sesión que no trae una sesión.");
            }

            return wasRegisterSessionStarted;
        }

        internal void Disconnect()
        {
            _invitations.ClearAcceptance();
            _lobbyRoomState.RoomEntryUntil = null;
            _moderationChannel.Close();
            _heartbeatSupervisor.Stop();
            _recoveryCoordinator.Reset();
            _friendsChannel.Close();
            _lobbyChannel.Close();
            _friendsSubscription.ClearPending();
            _lobbyRoomState.BoundRoomId = null;
            _lobbyRoomState.PendingLeaveRequests = LobbyRoomState.NoPendingLeaveRequests;
            _lobbyRoomState.FinishedLeaveRoomId = null;
            _lobbyRoomState.FinishedLeaveMatchId = null;
            _sessionState.Reset();
            _friendsState.Reset();
            _lobbyLifecycle.ClearRoom();
        }

        internal void DisconnectAndNotify(string messageKey)
        {
            string resolvedMessageKey = ResolveDisconnectionMessageKey(messageKey);

            Disconnect();

            ConnectionLost?.Invoke(
                _eventSender,
                new ServerEventArgs<string>(resolvedMessageKey));
        }

        private string ResolveDisconnectionMessageKey(string messageKey)
        {
            string resolvedMessageKey = messageKey;

            if (_sessionState.IsGuestSession)
            {
                if (messageKey == SessionState.InvalidSessionErrorKey)
                {
                    resolvedMessageKey = GuestInvalidSessionKey;
                }
                else if (messageKey == ServerRecovery.ExhaustedMessageKey)
                {
                    resolvedMessageKey = GuestConnectionLostKey;
                }
                else if (messageKey == ServerRecovery.StoppedMessageKey)
                {
                    resolvedMessageKey = GuestRecoveryStoppedKey;
                }
                else if (messageKey == ServerRecovery.ServerFaultExhaustedMessageKey)
                {
                    resolvedMessageKey = GuestServerFaultKey;
                }
            }

            return resolvedMessageKey;
        }
    }
}