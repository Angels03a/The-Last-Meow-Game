using System;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyRoomState
    {
        internal const int NoPendingLeaveRequests = 0;

        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyRoomState));
        private readonly object _eventSender;
        private readonly Action _resetChatRecoveryAttempts;

        internal LobbyRoomState(object eventSender, Action resetChatRecoveryAttempts)
        {
            _eventSender = eventSender;
            _resetChatRecoveryAttempts = resetChatRecoveryAttempts;
        }

        internal event EventHandler<ServerEventArgs<LobbyRoom>> Changed;

        internal LobbyRoom CurrentRoom { get; private set; }

        internal LobbyCountdown Countdown { get; } = new LobbyCountdown();

        internal bool IsRoomCreationPending { get; set; }
        internal int? EnteringRoomId { get; set; }
        internal long? RoomEntryUntil { get; set; }
        internal int PendingLeaveRequests { get; set; }
        internal int? FinishedLeaveRoomId { get; set; }
        internal Guid? FinishedLeaveMatchId { get; set; }
        internal int? BoundRoomId { get; set; }

        internal bool CanRequestRoomEntry
        {
            get
            {
                bool canRequest = CurrentRoom == null && !HasPendingRoomActivity();

                return canRequest;
            }
        }

        internal bool IsEnteringRoom(LobbyRoom lobbyRoom)
        {
            bool isEnteringRoom = lobbyRoom != null && lobbyRoom.RoomId == EnteringRoomId;

            return isEnteringRoom;
        }

        internal bool IsCurrentRoom(LobbyRoom lobbyRoom)
        {
            bool isCurrentRoom = CurrentRoom != null && HasSameRoomId(lobbyRoom);

            return isCurrentRoom;
        }

        internal void Apply(LobbyRoom lobbyRoom, bool isPublicationRequested = true)
        {
            if (IsNewerSnapshot(lobbyRoom))
            {
                if (!IsCurrentRoom(lobbyRoom))
                {
                    _resetChatRecoveryAttempts();
                }

                CurrentRoom = lobbyRoom;
                Countdown.ApplyRoom(lobbyRoom);
                if (isPublicationRequested)
                {
                    Changed?.Invoke(_eventSender, new ServerEventArgs<LobbyRoom>(lobbyRoom));
                }
            }
        }

        internal void Clear()
        {
            CurrentRoom = null;
        }

        internal void NotifyRoomChanged(LobbyRoom lobbyRoom)
        {
            bool isCurrentRoom = IsCurrentRoom(lobbyRoom);
            bool isEnteringRoom = IsEnteringRoom(lobbyRoom);

            if (isCurrentRoom || isEnteringRoom)
            {
                Apply(lobbyRoom);
            }
            else
            {
                _log.Debug("Se ignoró el aviso de una sala que no es la sala actual del jugador.");
            }
        }

        private bool IsNewerSnapshot(LobbyRoom lobbyRoom)
        {
            bool isNewer = lobbyRoom != null;

            if (IsCurrentRoom(lobbyRoom))
            {
                isNewer = lobbyRoom.Version > CurrentRoom.Version;
            }

            return isNewer;
        }

        private bool HasPendingRoomActivity()
        {
            return IsRoomCreationPending || HasPendingRoomMovement();
        }

        private bool HasPendingRoomMovement()
        {
            return PendingLeaveRequests != NoPendingLeaveRequests || EnteringRoomId.HasValue;
        }

        private bool HasSameRoomId(LobbyRoom lobbyRoom)
        {
            return lobbyRoom != null && CurrentRoom.RoomId == lobbyRoom.RoomId;
        }
    }
}