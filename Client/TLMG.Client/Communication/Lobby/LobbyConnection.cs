using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyConnection : ILobbyConnection
    {
        private const int NoRoomId = 0;
        private const int RoomOperationConfirmationMilliseconds = 10000;
        private readonly SessionState _session;
        private readonly RoomInvitationConnection _invitations;
        private readonly MatchRecoveryState _recoveryState;
        private readonly LobbyLifecycle _lifecycle;
        private readonly LobbyChannel _channel;
        private readonly LobbyRoomState _roomState;
        private readonly LobbySettingsConnection _settings;
        private readonly LobbyMembershipNotifications _notifications;
        private readonly ChatConnection _chat;
        private readonly Stopwatch _clock;

        internal LobbyConnection(SessionState session, LobbyChannel channel, LobbyRoomState roomState,
            LobbySettingsConnection settings, LobbyMembershipNotifications notifications, ChatConnection chat,
            Stopwatch clock, RoomInvitationConnection invitations, MatchRecoveryState recoveryState,
            LobbyLifecycle lifecycle)
        {
            _session = session;
            _invitations = invitations;
            _recoveryState = recoveryState;
            _lifecycle = lifecycle;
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

        public event EventHandler<ServerEventArgs<LobbyRoomTransition>> ChangeCardsPerPlayerResultReceived
        {
            add { _settings.ChangeCardsPerPlayerResultReceived += value; }
            remove { _settings.ChangeCardsPerPlayerResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<LobbyRoomTransition>> ReadinessResultReceived
        {
            add { _settings.ReadinessResultReceived += value; }
            remove { _settings.ReadinessResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<MatchStartAuthorization>> MatchStartResultReceived
        {
            add { _settings.MatchStartResultReceived += value; }
            remove { _settings.MatchStartResultReceived -= value; }
        }

        public event EventHandler CountdownChanged
        {
            add { _roomState.Countdown.Changed += value; }
            remove { _roomState.Countdown.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<LobbyRoomTransition>> CreateRoomResultReceived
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

        public bool HasRegisteredSession { get { return _session.HasRegisteredSession; } }
        public LobbyRoom CurrentRoom { get { return _roomState.CurrentRoom; } }
        public bool IsRoomCreationPending { get { return _roomState.IsRoomCreationPending; } }
        public int PlayerUserId { get { return _session.PlayerUserId; } }
        public bool IsChatSubscribed { get { return _chat.IsSubscribed; } }
        public bool IsCountdownVisible { get { return _roomState.Countdown.IsVisible; } }
        public int CountdownSecondsRemaining { get { return _roomState.Countdown.SecondsRemaining; } }

        public bool CreateRoom()
        {
            void SendRoomCreation()
            {
                _channel.CreateRoom(_session.SessionToken);
            }

            bool wasCreateRoomSent = false;

            bool canCreateRoom = _session.HasRegisteredSession && _roomState.CanRequestRoomEntry
                && !_invitations.IsAcceptancePending;

            if (canCreateRoom && _lifecycle.Open())
            {
                wasCreateRoomSent = ConnectionSender.TrySend(SendRoomCreation,
                    "crear una sala", _lifecycle.Close);
                _roomState.IsRoomCreationPending = wasCreateRoomSent;
            }

            return wasCreateRoomSent;
        }

        public bool LeaveLobby()
        {
            void SendRoomDeparture()
            {
                _channel.LeaveLobby(_session.SessionToken);
            }

            bool wasRequestLeaveLobbySent = false;
            if (!_roomState.FinishedLeaveRoomId.HasValue)
            {
                _lifecycle.ClearRoom();

                if (_lifecycle.Open())
                {
                    wasRequestLeaveLobbySent = ConnectionSender.TrySend(SendRoomDeparture,
                        "salir de una sala", _lifecycle.Close);
                    if (wasRequestLeaveLobbySent)
                    {
                        _roomState.PendingLeaveRequests++;
                    }
                }
            }

            return wasRequestLeaveLobbySent;
        }

        public bool LeaveFinishedMatch(Guid matchId)
        {
            void SendMatchDeparture()
            {
                _channel.LeaveLobby(_session.SessionToken);
            }

            bool wasSent = false;
            bool hasFinishedMatchRoom = _roomState.CurrentRoom != null && _roomState.CurrentRoom.MatchId == matchId;

            if (hasFinishedMatchRoom
                && _roomState.PendingLeaveRequests == LobbyRoomState.NoPendingLeaveRequests
                && _lifecycle.Open())
            {
                int roomId = _roomState.CurrentRoom.RoomId;
                wasSent = ConnectionSender.TrySend(SendMatchDeparture,
                    "salir de la partida terminada", _lifecycle.Close);
                if (wasSent)
                {
                    _roomState.FinishedLeaveRoomId = roomId;
                    _roomState.FinishedLeaveMatchId = matchId;
                    _roomState.PendingLeaveRequests++;
                }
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

        internal bool EnterLobby(int roomId)
        {
            void SendRoomEntry()
            {
                _channel.EnterLobby(_session.SessionToken, roomId);
            }

            bool wasRequestEnterLobbySent = false;

            bool canRequestEntry = _session.HasSession && roomId > NoRoomId && _roomState.CanRequestRoomEntry;

            if (canRequestEntry)
            {
                bool hasPendingTransition = _invitations.IsAcceptancePending || _recoveryState.LobbyUntil.HasValue;

                if (!hasPendingTransition && _lifecycle.Open())
                {
                    wasRequestEnterLobbySent = ConnectionSender.TrySend(SendRoomEntry,
                        "entrar a una sala", _lifecycle.Close);

                    if (wasRequestEnterLobbySent)
                    {
                        _roomState.EnteringRoomId = roomId;
                        _roomState.RoomEntryUntil =
                            _clock.ElapsedMilliseconds + RoomOperationConfirmationMilliseconds;
                    }
                }
            }

            return wasRequestEnterLobbySent;
        }
    }
}