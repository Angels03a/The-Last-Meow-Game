using System;
using System.ServiceModel;
using System.Windows.Threading;
using log4net;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager : IProfileSessionContext, IAccountSessionContext
    {
        internal const int NoUserId = 0;
        private const int RoomOperationConfirmationMilliseconds = 10000;
        private const int NoInvitationId = 0;
        private const string RoomOperationErrorKey = "Common_UnexpectedError";
        private const string InvalidSessionErrorKey = "Common_InvalidSessionError";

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
        private string _sessionToken;
        private long? _invitationAcceptanceUntil;

        public ServerConnectionManager(Dispatcher interfaceDispatcher)
        {
            _interfaceDispatcher = interfaceDispatcher;
            _friendsChannel = new FriendsChannel(OnServerChannelEnded, OpenConnection);
            _lobbyChannel = new LobbyChannel(OnServerChannelEnded, OpenConnection);
            _matchChannel = new MatchChannel(OnMatchChannelEnded, OpenConnection);
            _matchState = new MatchState(_heartbeatClock);
            _matchSubscription = new MatchSubscription(this, _matchChannel, _matchState,
                _heartbeatClock, RecoveryReplyMilliseconds);
            _matchNotifications = new MatchActionNotifications(this, _matchChannel);
            _matchConnection = new MatchConnection(this, _matchChannel, _matchState,
                _matchSubscription, _matchNotifications);
            _chatChannel = new ChatChannel(OnServerChannelEnded, OpenConnection);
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

        public string SessionToken { get { return _sessionToken; } }
        public bool HasSession { get { return !string.IsNullOrEmpty(_sessionToken); } }
        public bool IsGuestSession { get; private set; }
        public bool HasRegisteredSession { get { return HasSession && !IsGuestSession; } }

        public LobbyRoom CurrentRoom { get { return _lobbyRoomState.CurrentRoom; } }

        internal ILobbyConnection Lobby { get { return _lobbyConnection; } }

        internal IMatchConnection Match { get { return _matchConnection; } }

        internal MatchSubscription MatchSubscription { get { return _matchSubscription; } }

        internal MatchActionNotifications MatchNotifications { get { return _matchNotifications; } }

        internal bool IsMatchSubscribed { get { return _matchState.IsSubscribed; } }

        private MatchView CurrentMatchView { get { return _matchState.CurrentView; } }

        internal LobbyMembershipNotifications LobbyMembership { get { return _lobbyMembershipNotifications; } }

        internal bool IsInvitationAcceptancePending { get { return _invitationAcceptanceUntil.HasValue; } }

        internal bool IsLobbyRecoveryPending { get { return _recoveryLobbyUntil.HasValue; } }

        internal bool CanReceiveRoomInvitation => HasSession && _friendsChannel.IsAvailable
            && _lobbyRoomState.CanRequestRoomEntry && !_invitationAcceptanceUntil.HasValue
            && !IsMatchRecoveryPending && !IsMatchRecoveryExhausted;

        public bool HasCurrentRoom { get { return CurrentRoom != null; } }

        public int PlayerUserId { get; private set; }

        public string PlayerNickname { get; private set; }

        public bool StartRegisteredSession(OperationLogInResult operationLogInResult)
        {
            bool wasRegisterSessionStarted = false;
            Disconnect();

            if (IsRegisteredSessionResult(operationLogInResult))
            {
                _sessionToken = operationLogInResult.SessionToken;
                IsGuestSession = operationLogInResult.IsGuest;
                PlayerUserId = operationLogInResult.UserId;
                PlayerNickname = operationLogInResult.Nickname;
                wasRegisterSessionStarted = true;
                RequestRecovery();
                DiscoverRecoveryContext(notifyMatchContextEnded: false);
                if (HasSession)
                {
                    StartHeartbeat();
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
            StopHeartbeat();
            ResetRecovery();
            _friendsChannel.Close();
            _lobbyChannel.Close();
            _friendsSubscriptionUntil = null;
            _lobbyRoomState.BoundRoomId = null;
            _lobbyRoomState.PendingLeaveRequests = LobbyRoomState.NoPendingLeaveRequests;
            _lobbyRoomState.FinishedLeaveRoomId = null;
            _lobbyRoomState.FinishedLeaveMatchId = null;
            _sessionToken = null;
            IsGuestSession = false;
            PlayerUserId = NoUserId;
            PlayerNickname = null;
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
                    MatchContextEnded?.Invoke(this, EventArgs.Empty);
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
            bool wasRecoveringLobby = _recoveryLobbyUntil.HasValue;
            CancelMatchRecovery();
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

        private bool IsRegisteredSessionResult(OperationLogInResult operationLogInResult)
        {
            bool hasSuccess = operationLogInResult != null && operationLogInResult.IsSuccess;
            bool hasToken = hasSuccess && !string.IsNullOrEmpty(operationLogInResult.SessionToken);

            return hasToken;
        }

        private bool TryOpenFriendsChannel()
        {
            bool wasFriendsChannelOpened = false;

            try
            {
                _friendsChannel.Open(new FriendsCallback(this));
                _friendsSubscriptionUntil = _heartbeatClock.ElapsedMilliseconds + RecoveryReplyMilliseconds;
                SendConnectionRequest(_friendsChannel.Channel, _friendsConnection.SendSubscription);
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
            _recoveryLobbyUntil = null;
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
            _friendsSubscriptionUntil = null;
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

        void IProfileSessionContext.UpdateNickname(string nickname)
        {
            PlayerNickname = nickname;
        }

        private static ResultType CreateFailedResult<ResultType>(string errorKey)
            where ResultType : OperationResult, new()
        {
            ResultType failedResult = OperationResultNormalizer.CreateFailure<ResultType>(errorKey);

            return failedResult;
        }

        private static void CloseClientSafely(ICommunicationObject client)
        {
            ChannelCloser.Close(client);
        }
    }
}