namespace TLMG.Services.Sessions
{
    public sealed class LobbyDeparture
    {
        public LobbyDeparture(int userId, RoomExitCause exitCause, bool hasLeftAuthorizedMatch)
        {
            UserId = userId;
            ExitCause = exitCause;
            HasLeftAuthorizedMatch = hasLeftAuthorizedMatch;
        }

        public int UserId { get; }

        public RoomExitCause ExitCause { get; }

        public bool HasLeftAuthorizedMatch { get; }
    }
}
