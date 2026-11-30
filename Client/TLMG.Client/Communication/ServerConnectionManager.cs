using System;
using System.ServiceModel;
using System.Windows.Threading;
using log4net;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager : IAccountSessionContext
    {
        internal const int NoUserId = SessionState.NoUserId;
        private const int RoomOperationConfirmationMilliseconds = 10000;
        private const int NoInvitationId = 0;
        private const string RoomOperationErrorKey = "Common_UnexpectedError";

        private static readonly ILog _log = LogManager.GetLogger(typeof(ServerConnectionManager));

        private readonly Dispatcher _interfaceDispatcher;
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
        private long? _invitationAcceptanceUntil;

        public ServerConnectionManager(Dispatcher interfaceDispatcher)
        {
            _interfaceDispatcher = interfaceDispatcher;
            _recoveryState = new MatchRecoveryState(this);
            _friendsChannel = new FriendsChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _lobbyChannel = new LobbyChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _matchChannel = new MatchChannel(OnMatchChannelEnded, ConnectionTimeouts.Open);
            _matchState = new MatchState(_heartbeatClock);
            _matchSubscription = new MatchSubscription(this, _matchChannel, _matchState,
                _heartbeatClock, RecoveryCoordinator.ReplyMilliseconds);
            _matchNotifications = new MatchActionNotifications(this, _matchChannel);
            _matchConnection = new MatchConnection(this, _matchChannel, _matchState,
                _matchSubscription, _matchNotifications);
            _chatChannel = new ChatChannel(OnServerChannelEnded, ConnectionTimeouts.Open);
            _chatConnection = new ChatConnection(this, _chatChannel, _heartbeatClock);
            _lobbyRoomState = new LobbyRoomState(this, _chatConnection);
            _lobbySettingsConnection = new LobbySettingsConnection(this, _lobbyChannel, _lobbyRoomState);
            _lobbyMembershipNotifications = new LobbyMembershipNotifications(this, _lobbyRoomState, _heartbeatClock);
            _lobbyConnection = new LobbyConnection(this, _lobbyChannel, _lobbyRoomState,
                _lobbySettingsConnection, _lobbyMembershipNotifications, _chatConnection, _heartbeatClock);
            _friendsNotifications = new FriendsNotifications(this, _friendsState);
            _friendsConnection = new FriendsConnection(this, _friendsChannel, _friendsNotifications);
            _moderationChannel = new ModerationChannel(interfaceDispatcher, _heartbeatClock);
            _moderationConnection = new ModerationConnection(this, _moderationChannel);
            _heartbeatMonitor = new HeartbeatMonitor(_sessionState, _heartbeatClock, IsKnownHeartbeatCallback);
            _recoveryContextConnection = new RecoveryContextConnection(_sessionState);
            _lobbyRecovery = new LobbyRecovery(_sessionState, _heartbeatClock, _recoveryState,
                _lobbyRoomState, _lobbyChannel, OpenLobbyChannel, CloseLobbyChannel, TrySend);
            _matchRecovery = new MatchRecovery(_sessionState, _heartbeatClock, _recoveryState,
                _lobbyRoomState, _matchState, _matchSubscription, _lobbyRecovery,
                _recoveryContextConnection, ClearCurrentRoom, DisconnectAndNotifyConnectionLost,
                _matchNotifications.PublishError);

            long? GetInvitationDeadline()
            {
                return _invitationAcceptanceUntil;
            }

            _recoveryCoordinator = new RecoveryCoordinator(_sessionState, _recoveryState, _matchRecovery,
                _matchState, _matchSubscription, _lobbyRoomState, _friendsChannel, _chatChannel,
                _chatConnection, _heartbeatMonitor, GetInvitationDeadline, TryOpenFriendsChannel,
                CloseFriendsChannel, CloseLobbyChannel);
            _heartbeatSupervisor = new HeartbeatSupervisor(interfaceDispatcher, _heartbeatClock, _sessionState,
                _heartbeatMonitor, _moderationChannel.CheckTimeout, _recoveryCoordinator.Advance,
                ScheduleRecovery, PulseNextActiveLink);
        }

        public event EventHandler<ServerEventArgs<RoomInvitation>> RoomInvitationReceived;

        public event EventHandler<ServerEventArgs<OperationAcceptRoomInvitationResult>>
            AcceptInvitationResultReceived;

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> EnterLobbyResultReceived
        {
            add { _lobbyMembershipNotifications.EnterLobbyResultReceived += value; }
            remove { _lobbyMembershipNotifications.EnterLobbyResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<LobbyRoom>> LobbyRoomChanged
        {
            add { _lobbyRoomState.Changed += value; }
            remove { _lobbyRoomState.Changed -= value; }
        }

        public event EventHandler ConnectionLost;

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

        internal bool IsInvitationAcceptancePending { get { return _invitationAcceptanceUntil.HasValue; } }

        internal bool IsLobbyRecoveryPending { get { return _recoveryState.LobbyUntil.HasValue; } }

        internal bool CanReceiveRoomInvitation => HasSession && _friendsChannel.IsAvailable
            && _lobbyRoomState.CanRequestRoomEntry && !_invitationAcceptanceUntil.HasValue
            && !IsMatchRecoveryPending && !IsMatchRecoveryExhausted;

        public bool HasCurrentRoom { get { return CurrentRoom != null; } }

        public int PlayerUserId { get { return _sessionState.PlayerUserId; } }

        public string PlayerNickname { get { return _sessionState.PlayerNickname; } }

        public bool StartRegisteredSession(OperationLogInResult operationLogInResult)
        {
            bool wasRegisterSessionStarted = false;
            Disconnect();

            if (_sessionState.TryStart(operationLogInResult))
            {
                wasRegisterSessionStarted = true;
                RequestRecovery();
                _matchRecovery.Discover(notifyMatchContextEnded: false);
                if (HasSession)
                {
                    _heartbeatSupervisor.Start();
                }
                else
                {
                    wasRegisterSessionStarted = false;
                }
            }
            else
            {
                _log.Warn("Se ignoró un resultado de inicio de sesión que no trae una sesión.");
            }

            return wasRegisterSessionStarted;
        }

        public void Disconnect()
        {
            _invitationAcceptanceUntil = null;
            _lobbyRoomState.RoomEntryUntil = null;
            _moderationChannel.Close();
            _heartbeatSupervisor.Stop();
            _recoveryCoordinator.Reset();
            _friendsChannel.Close();
            _lobbyChannel.Close();
            _recoveryCoordinator.FriendsSubscriptionUntil = null;
            _lobbyRoomState.BoundRoomId = null;
            _lobbyRoomState.PendingLeaveRequests = LobbyRoomState.NoPendingLeaveRequests;
            _lobbyRoomState.FinishedLeaveRoomId = null;
            _lobbyRoomState.FinishedLeaveMatchId = null;
            _sessionState.Reset();
            _friendsState.Reset();
            ClearCurrentRoom();
        }

        public bool AcceptRoomInvitation(int invitationId)
        {
            bool wasAcceptRoomInvitationSent = false;

            if (CanReceiveRoomInvitation && invitationId > NoInvitationId)
            {
                wasAcceptRoomInvitationSent = _friendsConnection.SendRoomAcceptance(invitationId);

                if (wasAcceptRoomInvitationSent)
                {
                    _invitationAcceptanceUntil = _heartbeatClock.ElapsedMilliseconds
                        + RoomOperationConfirmationMilliseconds;
                }
            }

            return wasAcceptRoomInvitationSent;
        }

        public bool EnterLobby(int roomId)
        {
            bool wasSent = _lobbyConnection.EnterLobby(roomId);

            return wasSent;
        }

        internal void RunOnInterface(Action action)
        {
            _interfaceDispatcher.BeginInvoke(action);
        }
        internal void RunOnInterfaceIfCurrent(IHeartbeatCallback callback, Action notification)
        {
            void DeliverCurrentNotification()
            {
                RunIfCurrentCallback(callback, notification);
            }

            RunOnInterface(DeliverCurrentNotification);
        }

        internal void NotifyPlayerExpelled(LobbyCallback callback, int roomId)
        {
            bool isCurrentRoom = callback != null && ReferenceEquals(callback, _lobbyChannel.Callback)
                && CurrentRoom != null && CurrentRoom.RoomId == roomId && HasSession;

            if (isCurrentRoom)
            {
                bool wasInMatch = CurrentRoom.MatchId.HasValue;
                ClearCurrentRoom();
                CloseLobbyChannel();
                bool hasExpulsionSubscribers = _moderationConnection.NotifyPlayerExpelled(roomId);

                if (wasInMatch && !hasExpulsionSubscribers)
                {
                    _recoveryState.NotifyContextEnded();
                }
            }
            else
            {
                _log.WarnFormat("Se ignoró la expulsión de la sala {0}: no coincide con la sala actual.",
                    roomId);
            }
        }

        internal void NotifyRoomInvitationReceived(RoomInvitation roomInvitation)
        {
            RoomInvitationReceived?.Invoke(this, new ServerEventArgs<RoomInvitation>(roomInvitation));
        }

        internal void NotifyAcceptInvitationResultReceived(
            OperationAcceptRoomInvitationResult operationAcceptRoomInvitationResult)
        {
            if (_invitationAcceptanceUntil.HasValue && HasSession)
            {
                if (_heartbeatClock.ElapsedMilliseconds >= _invitationAcceptanceUntil.Value)
                {
                    CloseFriendsChannel();
                }
                else
                {
                    _invitationAcceptanceUntil = null;
                    operationAcceptRoomInvitationResult = NormalizeOperationResult(operationAcceptRoomInvitationResult);
                    AcceptInvitationResultReceived?.Invoke(this,
                        new ServerEventArgs<OperationAcceptRoomInvitationResult>(operationAcceptRoomInvitationResult));
                }
            }
            else
            {
                _log.Warn("Se ignoró una confirmación de invitación sin una aceptación pendiente.");
            }
        }

        internal static ResultType NormalizeOperationResult<ResultType>(ResultType result)
            where ResultType : OperationResult, new()
        {
            const string UnexpectedErrorKey = "Common_UnexpectedError";
            ResultType normalizedResult = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);

            return normalizedResult;
        }

        internal void NotifyLobbyRoomChanged(LobbyRoom lobbyRoom)
        {
            bool isCurrentRoom = _lobbyRoomState.IsCurrentRoom(lobbyRoom);
            bool isEnteringRoom = _lobbyRoomState.IsEnteringRoom(lobbyRoom);

            if (isCurrentRoom || isEnteringRoom)
            {
                _lobbyRoomState.Apply(lobbyRoom);
            }
            else
            {
                _log.Debug("Se ignoró el aviso de una sala que no es la sala actual del jugador.");
            }
        }
        private void RunIfCurrentCallback(IHeartbeatCallback callback, Action notification)
        {
            bool isCurrentCallback = callback != null
                && (ReferenceEquals(callback, _friendsChannel.Callback)
                    || ReferenceEquals(callback, _lobbyChannel.Callback));

            if (isCurrentCallback)
            {
                notification();
            }
            else
            {
                _log.Debug("Se ignoró un aviso de un canal con el servidor que ya no está vigente.");
            }
        }

        internal void ClearCurrentRoom()
        {
            bool wasRecoveringLobby = _recoveryState.LobbyUntil.HasValue;
            _recoveryState.Cancel();
            _lobbyRoomState.BoundRoomId = null;
            _lobbyRoomState.Clear();
            if (wasRecoveringLobby)
            {
                CloseLobbyChannel();
            }
            _matchState.ClearView();
            _chatConnection.Close();
            _matchSubscription.Close();
            _lobbyRoomState.Countdown.ResetTimerForMatchStart();
            _lobbyRoomState.IsRoomCreationPending = false;
            _lobbyRoomState.EnteringRoomId = null;
            _lobbyRoomState.RoomEntryUntil = null;
        }

        private bool TryOpenFriendsChannel()
        {
            bool wasFriendsChannelOpened = false;

            try
            {
                _friendsChannel.Open(new FriendsCallback(this));
                _recoveryCoordinator.FriendsSubscriptionUntil = _heartbeatClock.ElapsedMilliseconds
                    + RecoveryCoordinator.ReplyMilliseconds;
                ConnectionTimeouts.Send(_friendsChannel.Channel, _friendsConnection.SendSubscription);
                wasFriendsChannelOpened = true;
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al abrir el canal de amigos.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al abrir el canal de amigos.", timeoutException);
            }

            if (!wasFriendsChannelOpened)
            {
                CloseFriendsChannel();
            }
            return wasFriendsChannelOpened;
        }

        internal bool OpenLobbyChannel()
        {
            bool isLobbyChannelOpen = _lobbyChannel.IsAvailable;

            if (!isLobbyChannelOpen && HasSession)
            {
                isLobbyChannelOpen = TryOpenLobbyChannel();

                if (!isLobbyChannelOpen)
                {
                    CloseLobbyChannel();
                }
            }

            return isLobbyChannelOpen;
        }

        private bool TryOpenLobbyChannel()
        {
            bool wasLobbyChannelOpened = false;

            try
            {
                _lobbyChannel.Open(new LobbyCallback(this));
                wasLobbyChannelOpened = true;
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al abrir el canal de lobby.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al abrir el canal de lobby.", timeoutException);
            }

            return wasLobbyChannelOpened;
        }

        internal bool TrySend(Action sendOperation, string operationDescription, Action onFailure)
        {
            bool wasSent = false;

            try
            {
                sendOperation();
                wasSent = true;
            }
            catch (CommunicationException communicationException)
            {
                _log.Error(string.Format("Error de comunicación al {0}.", operationDescription),
                    communicationException);
                onFailure();
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error(string.Format("Se agotó el tiempo al {0}.", operationDescription), timeoutException);
                onFailure();
            }

            return wasSent;
        }

        private void OnMatchChannelEnded(object sender, EventArgs eventArguments)
        {
            void CloseEndedChannel()
            {
                _matchSubscription.CloseIfCurrent(sender);
            }

            RunOnInterface(CloseEndedChannel);
        }

        private void OnServerChannelEnded(object sender, EventArgs eventArguments)
        {
            void HandleEndedChannel()
            {
                DisconnectIfCurrentChannelEnded(sender);
            }

            RunOnInterface(HandleEndedChannel);
        }

        private void DisconnectIfCurrentChannelEnded(object channel)
        {
            bool isFriendsChannel = ReferenceEquals(channel, _friendsChannel.Channel);
            bool isCurrentChannel = isFriendsChannel || ReferenceEquals(channel, _lobbyChannel.Channel);
            bool isChatChannel = _chatChannel.IsAvailable && ReferenceEquals(channel, _chatChannel.Channel);

            if (isChatChannel)
            {
                _chatConnection.Close();
            }
            else if (isFriendsChannel)
            {
                CloseFriendsChannel();
            }
            else if (isCurrentChannel)
            {
                CloseLobbyChannel();
            }
        }

        internal void CloseLobbyChannel()
        {
            bool wasEntryPending = _lobbyRoomState.RoomEntryUntil.HasValue;
            _lobbyRoomState.RoomEntryUntil = null;
            _lobbyRoomState.BoundRoomId = null;
            _lobbyRoomState.IsRoomCreationPending = false;
            _lobbyRoomState.EnteringRoomId = null;
            _recoveryState.LobbyUntil = null;
            _lobbyRoomState.PendingLeaveRequests = LobbyRoomState.NoPendingLeaveRequests;
            _lobbyRoomState.FinishedLeaveRoomId = null;
            _lobbyRoomState.FinishedLeaveMatchId = null;
            _lobbyChannel.Abort();
            if (CurrentRoom?.MatchId.HasValue == true)
            {
                RequestRecovery();
            }
            else if (CurrentRoom != null)
            {
                ClearCurrentRoom();
            }

            if (wasEntryPending && HasSession)
            {
                _lobbyMembershipNotifications.NotifyEntryFailure();
            }
        }

        internal void CloseFriendsChannel()
        {
            bool wasAcceptancePending = _invitationAcceptanceUntil.HasValue;
            _invitationAcceptanceUntil = null;
            _recoveryCoordinator.FriendsSubscriptionUntil = null;
            _friendsState.ClearFriends();
            _friendsChannel.Abort();

            if (wasAcceptancePending && HasSession)
            {
                AcceptInvitationResultReceived?.Invoke(this, new ServerEventArgs<OperationAcceptRoomInvitationResult>(
                    CreateFailedResult<OperationAcceptRoomInvitationResult>(RoomOperationErrorKey)));
            }
        }

        private void DisconnectAndNotifyConnectionLost()
        {
            Disconnect();
            ConnectionLost?.Invoke(this, EventArgs.Empty);
        }

        private static ResultType CreateFailedResult<ResultType>(string errorKey)
            where ResultType : OperationResult, new()
        {
            ResultType failedResult = OperationResultNormalizer.CreateFailure<ResultType>(errorKey);

            return failedResult;
        }
    }
}