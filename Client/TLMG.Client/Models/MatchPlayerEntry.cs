using System.Collections.Generic;

namespace TLMG.Client.Models
{
    public sealed class MatchPlayerEntry
    {
        public int UserId { get; set; }

        public string Nickname { get; set; }

        public string AvatarEmoji { get; set; } = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

        public int HandCardCount { get; set; }

        public int PileCardCount { get; set; }

        public int HiddenPileCardCount { get; set; }

        public int LivesCount { get; set; }

        public int MaximumLivesCount { get; set; }

        public bool IsEliminated { get; set; }

        public bool IsInTurn { get; set; }

        public IReadOnlyList<PileCardEntry> PileCards { get; set; }
    }
}