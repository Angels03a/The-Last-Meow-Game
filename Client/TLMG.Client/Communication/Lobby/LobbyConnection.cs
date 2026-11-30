using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyConnection : ILobbyConnection
    {
        private const int NoRoomId = 0;
        private const int RoomOperationConfirmationMilliseconds = 10000;
        private readonly ServerConnectionManager _connection;
        private readonly LobbyChannel _channel;
        private readonly LobbyRoomState _roomState;
        private readonly LobbySettingsConnection _settings;
        private readonly LobbyMembershipNotifications _notifications;
        private readonly ChatConnection _chat;
        private readonly Stopwatch _clock;

        internal LobbyConnection(ServerConnectionManager connection, LobbyChannel channel, LobbyRoomState roomState,
            LobbySettingsConnection settings, LobbyMembershipNotifications notifications, ChatConnection chat,
            Stopwatch clock)
        {
            _connection = connection;
            _channel = channel;
            _roomState = roomState;
            _settings = settings;
            _notifications = notifications;
            _chat = chat;
            _clock = clock;
        }

        public event EventHandler<ServerEventArgs<LobbyRoom>> LobbyRoomChanged
        {
            add { _roomState.Changed += value; }
            remove { _roomState.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ChangeCardsPerPlayerResultReceived
        {
            add { _settings.ChangeCardsPerPlayerResultReceived += value; }
            remove { _settings.ChangeCardsPerPlayerResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ReadinessResultReceived
        {
            add { _settings.ReadinessResultReceived += value; }
            remove { _settings.ReadinessResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationRequestMatchStartResult>> MatchStartResultReceived
        {
            add { _settings.MatchStartResultReceived += value; }
            remove { _settings.MatchStartResultReceived -= value; }
        }

        public event EventHandler CountdownChanged
        {
            add { _roomState.Countdown.Changed += value; }
            remove { _roomState.Countdown.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> CreateRoomResultReceived
        {
            add { _notifications.CreateRoomResultReceived += value; }
            remove { _notifications.CreateRoomResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationResult>> FinishedMatchLeaveResultReceived
        {
            add { _notifications.FinishedMatchLeaveResultReceived += value; }
            remove { _notifications.FinishedMatchLeaveResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<ChatMessage>> ChatMessageReceived
        {
            add { _chat.ChatMessageReceived += value; }
            remove { _chat.ChatMessageReceived -= value; }
        }

        public event EventHandler ChatAvailabilityChanged
        {
            add { _chat.ChatAvailabilityChanged += value; }
            remove { _chat.ChatAvailabilityChanged -= value; }
        }

        public bool HasRegisteredSession { get { return _connection.HasRegisteredSession; } }
        public LobbyRoom CurrentRoom { get { return _roomState.CurrentRoom; } }
        public bool IsRoomCreationPending { get { return _roomState.IsRoomCreationPending; } }
        public int PlayerUserId { get { return _connection.PlayerUserId; } }
        public bool IsChatSubscribed { get { return _chat.IsSubscribed; } }
        public bool IsCountdownVisible { get { return _roomState.Countdown.IsVisible; } }
        public int CountdownSecondsRemaining { get { return _roomState.Countdown.SecondsRemaining; } }

        public bool CreateRoom()
        {
            void SendRoomCreation()
            {
                _channel.CreateRoom(_connection.SessionToken);
            }

            bool wasCreateRoomSent = false;

            if (_connection.HasRegisteredSession && _roomState.CanRequestRoomEntry
                && !_connection.IsInvitationAcceptancePending && _connection.OpenLobbyChannel())
            {
                wasCreateRoomSent = ConnectionSender.TrySend(SendRoomCreation,
                    "crear una sala", _connection.CloseLobbyChannel);
                _roomState.IsRoomCreationPending = wasCreateRoomSent;
            }

            return wasCreateRoomSent;
        }

        internal bool EnterLobby(int roomId)
        {
            void SendRoomEntry()
            {
                _channel.EnterLobby(_connection.SessionToken, roomId);
            }

            bool wasRequestEnterLobbySent = false;

            if (_connection.HasSession && roomId > NoRoomId && _roomState.CanRequestRoomEntry
                && !_connection.IsInvitationAcceptancePending && !_connection.IsLobbyRecoveryPending
                && _connection.OpenLobbyChannel())
            {
                wasRequestEnterLobbySent = ConnectionSender.TrySend(SendRoomEntry,
                    "entrar a una sala", _connection.CloseLobbyChannel);

                if (wasRequestEnterLobbySent)
                {
                    _roomState.EnteringRoomId = roomId;
                    _roomState.RoomEntryUntil = _clock.ElapsedMilliseconds + RoomOperationConfirmationMilliseconds;
                }
            }

            return wasRequestEnterLobbySent;
        }

        public bool LeaveLobby()
        {
            void SendRoomDeparture()
            {
                _channel.LeaveLobby(_connection.SessionToken);
            }

            bool wasRequestLeaveLobbySent = false;
            if (!_roomState.FinishedLeaveRoomId.HasValue)
            {
                _connection.ClearCurrentRoom();

                if (_connection.OpenLobbyChannel())
                {
                    _roomState.PendingLeaveRequests++;
                    wasRequestLeaveLobbySent = ConnectionSender.TrySend(SendRoomDeparture,
                        "salir de una sala", _connection.CloseLobbyChannel);
                }
            }

            return wasRequestLeaveLobbySent;
        }

        public bool LeaveFinishedMatch(Guid matchId)
        {
            void SendMatchDeparture()
            {
                _channel.LeaveLobby(_connection.SessionToken);
            }

            bool wasSent = false;
            if (_roomState.CurrentRoom != null && _roomState.CurrentRoom.MatchId == matchId
                && _roomState.PendingLeaveRequests == LobbyRoomState.NoPendingLeaveRequests
                && _connection.OpenLobbyChannel())
            {
                _roomState.FinishedLeaveRoomId = _roomState.CurrentRoom.RoomId;
                _roomState.FinishedLeaveMatchId = matchId;
                _roomState.PendingLeaveRequests++;
                wasSent = ConnectionSender.TrySend(SendMatchDeparture,
                    "salir de la partida terminada", _connection.CloseLobbyChannel);
            }

            return wasSent;
        }

        public bool ChangeCardsPerPlayer(int cardsPerPlayerCount)
        {
            bool wasSent = _settings.ChangeCardsPerPlayer(cardsPerPlayerCount);

            return wasSent;
        }

        public bool ChangePlayerReadiness(bool isReadyToStartMatch)
        {
            bool wasSent = _settings.ChangePlayerReadiness(isReadyToStartMatch);

            return wasSent;
        }

        public bool SendChatMessage(string messageText)
        {
            bool wasSent = _chat.SendMessage(messageText);

            return wasSent;
        }

        public void RetryChatConnection()
        {
            _chat.Retry();
        }
    }
}