using System;

using log4net;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyLifecycle
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyLifecycle));
        private readonly SessionState _session;
        private readonly LobbyChannel _channel;
        private readonly LobbyRoomState _roomState;
        private readonly MatchRecoveryState _recoveryState;
        private readonly MatchState _matchState;
        private readonly ChatConnection _chatConnection;
        private readonly MatchSubscription _matchSubscription;
        private readonly LobbyMembershipNotifications _notifications;
        private readonly Func<LobbyCallback> _createCallback;
        private readonly Action _requestRecovery;
        private readonly Func<int, bool> _notifyExpelled;
        private readonly Action _reportLinkFailure;

        internal LobbyLifecycle(SessionState session, LobbyChannel channel, LobbyRoomState roomState,
            MatchRecoveryState recoveryState, MatchState matchState, ChatConnection chatConnection,
            MatchSubscription matchSubscription, LobbyMembershipNotifications notifications,
            Func<LobbyCallback> createCallback, Action requestRecovery, Func<int, bool> notifyExpelled,
            Action reportLinkFailure)
        {
            _session = session;
            _channel = channel;
            _roomState = roomState;
            _recoveryState = recoveryState;
            _matchState = matchState;
            _chatConnection = chatConnection;
            _matchSubscription = matchSubscription;
            _notifications = notifications;
            _createCallback = createCallback;
            _requestRecovery = requestRecovery;
            _notifyExpelled = notifyExpelled;
            _reportLinkFailure = reportLinkFailure;
        }

        internal bool Open()
        {
            bool isLobbyChannelOpen = _channel.IsAvailable;

            if (!isLobbyChannelOpen && _session.HasSession)
            {
                void OpenChannel()
                {
                    _channel.Open(_createCallback());
                }

                void HandleTransportFailure()
                {
                    Close();
                    _reportLinkFailure();
                }

                isLobbyChannelOpen = ConnectionSender.TrySend(OpenChannel, "abrir el canal de lobby",
                    HandleTransportFailure);
                if (!isLobbyChannelOpen && _channel.IsAvailable)
                {
                    _channel.Abort();
                }
            }

            return isLobbyChannelOpen;
        }

        internal void Close()
        {
            bool wasEntryPending = _roomState.RoomEntryUntil.HasValue;
            _roomState.RoomEntryUntil = null;
            _roomState.BoundRoomId = null;
            _roomState.IsRoomCreationPending = false;
            _roomState.EnteringRoomId = null;
            _recoveryState.LobbyUntil = null;
            _roomState.PendingLeaveRequests = LobbyRoomState.NoPendingLeaveRequests;
            _roomState.FinishedLeaveRoomId = null;
            _roomState.FinishedLeaveMatchId = null;
            _channel.Abort();
            if (_roomState.CurrentRoom?.MatchId.HasValue == true)
            {
                _requestRecovery();
            }
            else if (_roomState.CurrentRoom != null)
            {
                ClearRoom();
            }

            if (wasEntryPending && _session.HasSession)
            {
                _notifications.NotifyEntryFailure();
            }
        }

        internal void ClearRoom()
        {
            bool wasRecoveringLobby = _recoveryState.LobbyUntil.HasValue;
            _recoveryState.Cancel();
            _roomState.BoundRoomId = null;
            _roomState.Clear();
            if (wasRecoveringLobby)
            {
                Close();
            }
            _matchState.ClearView();
            _chatConnection.Close();
            _matchSubscription.Close();
            _roomState.Countdown.ResetTimerForMatchStart();
            _roomState.IsRoomCreationPending = false;
            _roomState.EnteringRoomId = null;
            _roomState.RoomEntryUntil = null;
        }

        internal void NotifyPlayerExpelled(LobbyCallback callback, int roomId)
        {
            bool isCurrentRoom = IsCurrentLobbyCallback(callback) && IsRoomOpen(roomId) && _session.HasSession;

            if (isCurrentRoom)
            {
                bool wasInMatch = _roomState.CurrentRoom.MatchId.HasValue;
                ClearRoom();
                Close();
                bool hasExpulsionSubscribers = _notifyExpelled(roomId);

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

        private bool IsCurrentLobbyCallback(LobbyCallback callback)
        {
            return callback != null && ReferenceEquals(callback, _channel.Callback);
        }

        private bool IsRoomOpen(int roomId)
        {
            return _roomState.CurrentRoom != null && _roomState.CurrentRoom.RoomId == roomId;
        }
    }
}