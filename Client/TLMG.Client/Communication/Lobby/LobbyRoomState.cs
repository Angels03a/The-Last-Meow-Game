using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyRoomState
    {
        private readonly ServerConnectionManager _connection;
        private readonly ChatConnection _chatConnection;

        internal LobbyRoomState(ServerConnectionManager connection, ChatConnection chatConnection)
        {
            _connection = connection;
            _chatConnection = chatConnection;
        }

        internal event EventHandler<ServerEventArgs<LobbyRoom>> Changed;

        internal LobbyRoom CurrentRoom { get; private set; }

        internal LobbyCountdown Countdown { get; } = new LobbyCountdown();

        internal bool IsCurrentRoom(LobbyRoom lobbyRoom)
        {
            bool isCurrentRoom = CurrentRoom != null && lobbyRoom != null
                && CurrentRoom.RoomId == lobbyRoom.RoomId;

            return isCurrentRoom;
        }

        internal void Apply(LobbyRoom lobbyRoom, bool publish = true)
        {
            if (IsNewerSnapshot(lobbyRoom))
            {
                if (!IsCurrentRoom(lobbyRoom))
                {
                    _chatConnection.RecoveryAttempts = 0;
                }

                CurrentRoom = lobbyRoom;
                Countdown.ApplyRoom(lobbyRoom);
                if (publish)
                {
                    Changed?.Invoke(_connection, new ServerEventArgs<LobbyRoom>(lobbyRoom));
                }
            }
        }

        internal void Clear()
        {
            CurrentRoom = null;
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
    }
}