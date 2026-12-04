using System.Collections.Generic;

namespace TLMG.Services.Sessions
{
    public sealed class LobbyRoomSnapshot
    {
        public LobbyRoomSnapshot(int roomId, IReadOnlyList<PlayerSession> players, LobbyStartSnapshot start)
        {
            RoomId = roomId;
            Players = players;
            Start = start;
        }

        public int RoomId { get; }

        public IReadOnlyList<PlayerSession> Players { get; }

        public LobbyStartSnapshot Start { get; }
    }
}