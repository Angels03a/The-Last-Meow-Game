using System;
using System.Diagnostics;
using System.Windows.Threading;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ServerConnectionManager : IAccountSessionContext
    {
        internal const int NoUserId = SessionState.NoUserId;

        private const int NoRecoveryAttempts = 0;
        private readonly Stopwatch _heartbeatClock = Stopwatch.StartNew();
        private readonly ChannelNotifications _channelNotifications;
        private readonly HeartbeatConnections _heartbeatConnections;
        private readonly SessionLifecycle _sessionLifecycle;
        private readonly HeartbeatSupervisor _heartbeatSupervisor;
        private readonly MatchRecoveryState _recoveryState;
        private readonly MatchRecovery _matchRecovery;
        private readonly LobbyRecovery _lobbyRecovery;
        private readonly RecoveryCoordinator _recoveryCoordinator;
        private readonly RecoveryContextConnection _recoveryContextConnection;
        private readonly ServerRecoveryState _serverRecoveryState;
        private readonly ServerRecovery _serverRecovery;
        private readonly FriendsState _friendsState = new FriendsState();
        private readonly ModerationConnection _moderationConnection;
        private readonly ModerationChannel _moderationChannel;
        private readonly FriendsChannel _friendsChannel;
        private readonly ChatChannel _chatChannel;
        private readonly ChatConnection _chatConnection;
        private readonly FriendsConnection _friendsConnection;
        private readonly FriendsNotifications _friendsNotifications;
        private readonly MatchChannel _matchChannel;
        private readonly MatchState _matchState;
        private readonly MatchSubscription _matchSubscription;
        private readonly MatchActionNotifications _matchNotifications;
        private readonly MatchConnection _matchConnection;
        private readonly LobbyChannel _lobbyChannel;
        private readonly LobbyRoomState _lobbyRoomState;
        private readonly LobbySettingsConnection _lobbySettingsConnection;
        private readonly LobbyMembershipNotifications _lobbyMembershipNotifications;
        private readonly LobbyConnection _lobbyConnection;
        private readonly SessionState _sessionState = new SessionState();
        private readonly RoomInvitationConnection _invitations;
        private readonly FriendsSubscription _friendsSubscription;
        private readonly LobbyLifecycle _lobbyLifecycle;

        public ServerConnectionManager(Dispatcher interfaceDispatcher)
        {
            void OnServerChannelEnded(object sender, EventArgs eventArguments)
            {
                _channelNotifications.OnServerChannelEnded(sender, eventArguments);
            }

            void OnMatchChannelEnded(object sender, EventArgs eventArguments)
            {
                _channelNotifications.OnMatchChannelEnded(sender, eventArguments);
            }

            void RequestRecovery()
            {
                _matchRecovery.Request();
            }

            void HandleRejectedSubscription(string errorKey)
            {
                _matchRecovery.HandleRejectedSubscription(errorKey);
            }

            void CloseFriends()
            {
                _friendsSubscription.Close();
            }

            void CloseLobby()
            {
                _lobbyLifecycle.Close();
            }

            void ClearRoom()
            {
                _lobbyLifecycle.ClearRoom();
            }

            void CompleteRecoveryLobby(LobbyRoomTransition result)
            {
                _lobbyRecovery.Complete(result);
            }

            void DisconnectInvalidSession()
            {
                _sessionLifecycle.DisconnectAndNotify(SessionState.InvalidSessionErrorKey);
            }

            void EndRecoveredSession(string messageKey)
            {
                _sessionLifecycle.DisconnectAndNotify(messageKey);
            }

            void RestoreSecondaryLinks()
            {
                _friendsSubscription.RequestRecovery();
                _chatConnection.RecoveryAttempts = NoRecoveryAttempts;
            }

            void ResetChatRecoveryAttempts()
            {
                _chatConnection.RecoveryAttempts = NoRecoveryAttempts;
            }

            FriendsCallback CreateFriendsCallback()
            {
                FriendsCallback callback = new FriendsCallback(_channelNotifications, _friendsNotifications,
                    _heartbeatConnections, _invitations);

                return callback;
            }

            LobbyCallback CreateLobbyCallback()
            {
                LobbyCallback callback = new LobbyCallback(_channelNotifications, _heartbeatConnections,
                    _lobbySettingsConnection, _lobbyMembershipNotifications, _lobbyRoomState, _lobbyLifecycle);

                return callback;
            }

            ChatCallback CreateChatCallback()
            {
                ChatCallback callback = new ChatCallback(_channelNotifications, _heartbeatConnections,
                    _chatConnection);

                return callback;
            }

            MatchCallback CreateMatchCallback()
            {
                MatchCallback callback = new MatchCallback(_channelNotifications, _matchNotifications,
                    _heartbeatConnections, _matchSubscription);

                return callback;
            }

            void ScheduleRecovery(long nextStepAt)
            {
                _recoveryCoordinator.NextStepAt = nextStepAt;
            }

            _recoveryState = new MatchRecoveryState(this);
            _serverRecoveryState = new ServerRecoveryState(this);
            _friendsChannel = new FriendsChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _lobbyChannel = new LobbyChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _matchChannel = new MatchChannel(OnMatchChannelEnded, ConnectionTimeouts.Open);
            _chatChannel = new ChatChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _lobbyRoomState = new LobbyRoomState(this, ResetChatRecoveryAttempts);
            _matchState = new MatchState(_heartbeatClock);
            _matchNotifications = new MatchActionNotifications(this, _matchChannel);
            _matchSubscription = new MatchSubscription(this, _sessionState, _lobbyRoomState, _matchChannel,
                _matchState, _heartbeatClock, RecoveryCoordinator.ReplyMilliseconds, CreateMatchCallback,
                RequestRecovery, HandleRejectedSubscription);
            _chatConnection = new ChatConnection(this, _sessionState, _lobbyRoomState, _chatChannel,
                _heartbeatClock, CreateChatCallback);
            _invitations = new RoomInvitationConnection(this, _sessionState, _friendsChannel, _lobbyRoomState,
                _recoveryState, _heartbeatClock, CloseFriends);
            _friendsSubscription = new FriendsSubscription(_friendsChannel, _friendsState, _invitations,
                _heartbeatClock, CreateFriendsCallback, _sessionState, RequestServerVerification);
            _friendsNotifications = new FriendsNotifications(this, _friendsState, _friendsSubscription);
            _friendsConnection = new FriendsConnection(_sessionState, _lobbyRoomState, _friendsChannel,
                _friendsNotifications, _friendsSubscription);
            _moderationChannel = new ModerationChannel(interfaceDispatcher, _heartbeatClock);
            _moderationConnection = new ModerationConnection(_sessionState, _lobbyRoomState, _friendsConnection,
                _moderationChannel);
            _lobbyMembershipNotifications = new LobbyMembershipNotifications(this, _lobbyRoomState,
                _heartbeatClock, _recoveryState, CompleteRecoveryLobby, CloseLobby, ClearRoom);
            _lobbyLifecycle = new LobbyLifecycle(_sessionState, _lobbyChannel, _lobbyRoomState, _recoveryState,
                _matchState, _chatConnection, _matchSubscription, _lobbyMembershipNotifications,
                CreateLobbyCallback, RequestRecovery, _moderationConnection.NotifyPlayerExpelled,
                RequestServerVerification);
            _lobbySettingsConnection = new LobbySettingsConnection(this, _sessionState, _lobbyChannel,
                _lobbyRoomState, _lobbyLifecycle);
            _lobbyConnection = new LobbyConnection(_sessionState, _lobbyChannel, _lobbyRoomState,
                _lobbySettingsConnection, _lobbyMembershipNotifications, _chatConnection, _heartbeatClock,
                _invitations, _recoveryState, _lobbyLifecycle);
            _channelNotifications = new ChannelNotifications(interfaceDispatcher, _friendsChannel, _lobbyChannel,
                _chatChannel, _matchSubscription, _friendsSubscription, _lobbyLifecycle, _chatConnection,
                RequestServerVerification);
            _heartbeatConnections = new HeartbeatConnections(_sessionState, _heartbeatClock, _friendsChannel,
                _lobbyChannel, _chatChannel, _matchChannel, _friendsSubscription, _chatConnection,
                _matchSubscription, _channelNotifications, DisconnectInvalidSession, RequestServerVerification);
            _recoveryContextConnection = new RecoveryContextConnection(_sessionState, interfaceDispatcher);
            _lobbyRecovery = new LobbyRecovery(_sessionState, _heartbeatClock, _recoveryState,
                _lobbyRoomState, _lobbyChannel, _lobbyLifecycle.Open, _lobbyLifecycle.Close);
            _matchRecovery = new MatchRecovery(_sessionState, _heartbeatClock, _recoveryState,
                _lobbyRoomState, _matchState, _matchSubscription, _lobbyRecovery,
                _recoveryContextConnection, _lobbyLifecycle.ClearRoom, DisconnectInvalidSession,
                _matchNotifications.PublishError);
            _serverRecovery = new ServerRecovery(_sessionState, _heartbeatClock, _serverRecoveryState,
                _recoveryContextConnection, _matchRecovery, RestoreSecondaryLinks, EndRecoveredSession);
            _matchConnection = new MatchConnection(_sessionState, _lobbyRoomState, _recoveryState, _matchRecovery,
                _matchChannel, _matchState, _matchSubscription, _matchNotifications);
            _recoveryCoordinator = new RecoveryCoordinator(_sessionState, _recoveryState, _matchRecovery,
                _serverRecovery, _matchState, _matchSubscription, _lobbyRoomState, _friendsSubscription, _chatChannel,
                _chatConnection, _heartbeatConnections.Monitor, _invitations, _lobbyLifecycle.Close);
            _heartbeatSupervisor = new HeartbeatSupervisor(interfaceDispatcher, _heartbeatClock, _sessionState,
                _heartbeatConnections.Monitor, _moderationChannel.CheckTimeout, _recoveryCoordinator.Advance,
                ScheduleRecovery, _heartbeatConnections.PulseNextActiveLink);
            _sessionLifecycle = new SessionLifecycle(this, _sessionState, _invitations, _lobbyRoomState,
                _moderationChannel, _heartbeatSupervisor, _recoveryCoordinator, _friendsChannel, _lobbyChannel,
                _friendsSubscription, _friendsState, _lobbyLifecycle, _matchRecovery);
        }

        public event EventHandler<ServerEventArgs<RoomInvitation>> RoomInvitationReceived
        {
            add { _invitations.RoomInvitationReceived += value; }
            remove { _invitations.RoomInvitationReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<RoomInvitationAdmission>>
            AcceptInvitationResultReceived
        {
            add { _invitations.AcceptInvitationResultReceived += value; }
            remove { _invitations.AcceptInvitationResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<LobbyRoomTransition>> EnterLobbyResultReceived
        {
            add { _lobbyMembershipNotifications.EnterLobbyResultReceived += value; }
            remove { _lobbyMembershipNotifications.EnterLobbyResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<LobbyRoom>> LobbyRoomChanged
        {
            add { _lobbyRoomState.Changed += value; }
            remove { _lobbyRoomState.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<string>> ConnectionLost
        {
            add { _sessionLifecycle.ConnectionLost += value; }
            remove { _sessionLifecycle.ConnectionLost -= value; }
        }

        public event EventHandler RecoveryStateChanged
        {
            add { _recoveryState.Changed += value; }
            remove { _recoveryState.Changed -= value; }
        }

        internal event EventHandler ServerRecoveryChanged
        {
            add { _serverRecoveryState.Changed += value; }
            remove { _serverRecoveryState.Changed -= value; }
        }

        internal event EventHandler<ServerEventArgs<MatchView>> MatchRecoveryReady
        {
            add { _recoveryState.Ready += value; }
            remove { _recoveryState.Ready -= value; }
        }

        internal event EventHandler MatchContextEnded
        {
            add { _recoveryState.ContextEnded += value; }
            remove { _recoveryState.ContextEnded -= value; }
        }

        public event EventHandler<ServerEventArgs<string>> ChatErrorReceived
        {
            add { _chatConnection.ChatErrorReceived += value; }
            remove { _chatConnection.ChatErrorReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<ChatMessage>> ChatMessageReceived
        {
            add { _chatConnection.ChatMessageReceived += value; }
            remove { _chatConnection.ChatMessageReceived -= value; }
        }

        public event EventHandler ChatAvailabilityChanged
        {
            add { _chatConnection.ChatAvailabilityChanged += value; }
            remove { _chatConnection.ChatAvailabilityChanged -= value; }
        }

        internal IModerationConnection Moderation { get { return _moderationConnection; } }

        internal IFriendsConnection Friends { get { return _friendsConnection; } }

        internal FriendsNotifications FriendsNotifications { get { return _friendsNotifications; } }

        internal LobbySettingsConnection LobbySettings { get { return _lobbySettingsConnection; } }

        internal IProfileSessionContext Session { get { return _sessionState; } }

        public string SessionToken { get { return _sessionState.SessionToken; } }
        public bool HasSession { get { return _sessionState.HasSession; } }
        public bool IsGuestSession { get { return _sessionState.IsGuestSession; } }
        public bool HasRegisteredSession { get { return _sessionState.HasRegisteredSession; } }

        public LobbyRoom CurrentRoom { get { return _lobbyRoomState.CurrentRoom; } }

        internal ILobbyConnection Lobby { get { return _lobbyConnection; } }

        internal IMatchConnection Match { get { return _matchConnection; } }

        internal MatchSubscription MatchSubscription { get { return _matchSubscription; } }

        internal MatchActionNotifications MatchNotifications { get { return _matchNotifications; } }

        internal bool IsMatchSubscribed { get { return _matchState.IsSubscribed; } }

        internal LobbyMembershipNotifications LobbyMembership { get { return _lobbyMembershipNotifications; } }

        internal RoomInvitationConnection Invitations { get { return _invitations; } }

        internal bool IsInvitationAcceptancePending { get { return _invitations.IsAcceptancePending; } }

        internal bool IsLobbyRecoveryPending { get { return _recoveryState.LobbyUntil.HasValue; } }

        internal bool CanReceiveRoomInvitation { get { return _invitations.CanReceive; } }

        public bool HasCurrentRoom { get { return CurrentRoom != null; } }

        public int PlayerUserId { get { return _sessionState.PlayerUserId; } }

        public string PlayerNickname { get { return _sessionState.PlayerNickname; } }

        public bool IsMatchRecoveryPending { get { return _recoveryState.IsPending; } }
        public bool IsMatchRecoveryExhausted { get { return _recoveryState.IsExhausted; } }

        public bool IsServerRecoveryActive { get { return _serverRecoveryState.IsActive; } }

        internal ServerRecoveryPhase ServerRecoveryPhase { get { return _serverRecoveryState.Phase; } }

        internal bool HasServerRecoveryLostMatch { get { return _serverRecoveryState.HasLostMatchContext; } }

        internal bool HasServerRecoveryServerFault { get { return _serverRecoveryState.HasServerFault; } }

        internal int ServerRecoveryRemainingSeconds
        {
            get { return _serverRecoveryState.GetRemainingSeconds(_heartbeatClock.ElapsedMilliseconds); }
        }

        public bool IsChatSubscribed { get { return _chatConnection.IsSubscribed; } }

        public bool StartRegisteredSession(SessionAuthentication operationLogInResult)
        {
            bool wasStarted = _sessionLifecycle.StartRegisteredSession(operationLogInResult);

            return wasStarted;
        }

        public void Disconnect()
        {
            _sessionLifecycle.Disconnect();
        }

        public bool AcceptRoomInvitation(int invitationId)
        {
            bool wasSent = _invitations.Accept(invitationId);

            return wasSent;
        }

        public bool EnterLobby(int roomId)
        {
            bool wasSent = _lobbyConnection.EnterLobby(roomId);

            return wasSent;
        }

        public void RetryMatchRecovery()
        {
            _matchRecovery.Retry();
        }

        public SessionRecovery GetRecoveryContext()
        {
            SessionRecovery context = _recoveryContextConnection.GetRecoveryContext();

            return context;
        }

        public bool SendChatMessage(string messageText)
        {
            bool wasSent = _chatConnection.SendMessage(messageText);

            return wasSent;
        }

        public void RetryChatConnection()
        {
            _chatConnection.Retry();
        }

        internal void RequestServerVerification()
        {
            _serverRecovery.RequestVerification();
        }

        internal static ResultType NormalizeOperationResult<ResultType>(ResultType result)
            where ResultType : OperationResult, new()
        {
            ResultType normalizedResult = OperationResultNormalizer.Normalize(
                result, ErrorMessageHelper.UnexpectedErrorKey);

            return normalizedResult;
        }

        internal void ContinueServerRecovery()
        {
            _serverRecovery.Continue();
        }

        internal void StopServerRecovery()
        {
            _serverRecovery.Stop();
        }
    }
}