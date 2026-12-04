namespace TLMG.Domain.Engine
{
    public sealed class PlayerStanding
    {
        internal PlayerStanding(int playerId, int position, int points)
        {
            PlayerId = playerId;
            Position = position;
            Points = points;
        }

        public int PlayerId { get; }

        public int Position { get; }

        public int Points { get; }
    }
}
