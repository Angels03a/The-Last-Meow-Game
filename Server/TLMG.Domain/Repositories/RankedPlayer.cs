namespace TLMG.Domain.Repositories
{
    public class RankedPlayer
    {
        public string Nickname { get; set; }

        public string ProfileImage { get; set; }

        public int TotalPoints { get; set; }

        public int TotalWins { get; set; }

        public int TotalGamesPlayed { get; set; }
    }
}