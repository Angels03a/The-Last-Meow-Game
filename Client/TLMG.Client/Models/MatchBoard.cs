using System.Collections.Generic;

namespace TLMG.Client.Models
{
    public sealed class MatchBoard
    {
        public bool HasMatchView { get; set; }

        public int RoundNumber { get; set; }

        public string PhaseLabelKey { get; set; }

        public bool IsLocalPlayerTurn { get; set; }

        public bool CanPlaceCards { get; set; }

        public int CurrentBet { get; set; }

        public int MinimumBetValue { get; set; }

        public int MaximumBetValue { get; set; }

        public bool CanPlaceBet { get; set; }

        public bool CanWithdrawFromBet { get; set; }

        public string BetLeaderName { get; set; }

        public bool CanRevealCard { get; set; }

        public bool HasChallenge { get; set; }

        public int RevealedCount { get; set; }

        public int PromisedCount { get; set; }

        public TLMG.Client.UsersManagerReference.MatchChallengeStatus ChallengeOutcome { get; set; }

        public bool HasPunishment { get; set; }

        public bool CanChoosePunishment { get; set; }

        public bool IsBlindPunishment { get; set; }

        public string PunishmentChooserName { get; set; }

        public string PunishedPlayerName { get; set; }

        public IReadOnlyList<HandCardEntry> PunishmentCards { get; set; }

        public IReadOnlyList<MatchPlayerEntry> Players { get; set; }

        public MatchPlayerEntry LocalPlayer { get; set; }

        public MatchPlayerEntry OpponentLeft { get; set; }

        public MatchPlayerEntry OpponentTopLeft { get; set; }

        public MatchPlayerEntry OpponentTop { get; set; }

        public MatchPlayerEntry OpponentTopRight { get; set; }

        public MatchPlayerEntry OpponentRight { get; set; }

        public IReadOnlyList<HandCardEntry> HandCards { get; set; }

        public IReadOnlyList<PileCardEntry> OwnPileCards { get; set; }
    }
}
