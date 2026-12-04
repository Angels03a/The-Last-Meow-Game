using TLMG.Domain.Constants;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Engine
{
    /// <summary>
    /// Fixed mode rules for cards, Fatal Cats, challenges needed to win and the extra life (Domain v3 §1).
    /// </summary>
    public sealed class MatchModeRules
    {
        private const int SingleFatalCatCount = 1;
        private const int DoubleFatalCatCount = 2;
        private const int ShortMatchChallengesToWin = 2;
        private const int LongMatchChallengesToWin = 4;
        private const int FourCardsWinnerBonusPoints = 1;
        private const int SixCardsWinnerBonusPoints = 2;
        private const int EightCardsWinnerBonusPoints = 3;
        private const int FourCardsNonWinnerBonusPoints = 0;
        private const int SixCardsNonWinnerBonusPoints = 1;
        private const int EightCardsNonWinnerBonusPoints = 2;

        private MatchModeRules(int cardsPerPlayerCount, int fatalCatCount, int successfulChallengesToWin,
            int winnerBonusPoints, int nonWinnerBonusPoints)
        {
            CardsPerPlayerCount = cardsPerPlayerCount;
            WinnerBonusPoints = winnerBonusPoints;
            NonWinnerBonusPoints = nonWinnerBonusPoints;
            FatalCatCount = fatalCatCount;
            SuccessfulChallengesToWin = successfulChallengesToWin;
        }

        /// <summary>Cards dealt to each player (4, 6 or 8).</summary>
        public int CardsPerPlayerCount { get; }

        /// <summary>Fatal Cats dealt to each player.</summary>
        public int FatalCatCount { get; }

        /// <summary>Safe cards dealt to each player.</summary>
        public int SafeCardCount => CardsPerPlayerCount - FatalCatCount;

        /// <summary>Successful challenges needed to win.</summary>
        public int SuccessfulChallengesToWin { get; }

        /// <summary>Winner's bonus in this mode (+1, +2 or +3, Rule 5.0.1).</summary>
        public int WinnerBonusPoints { get; }

        /// <summary>Non-winner's bonus in this mode (0, +1 or +2, Rule 5.0.1).</summary>
        public int NonWinnerBonusPoints { get; }

        /// <summary>Whether this mode allows an extra life. Only eight-card mode does.</summary>
        public bool AllowsExtraLife => CardsPerPlayerCount == ValidationRules.EightCardsPerPlayerCount;

        public static bool TryCreateFromCardsPerPlayerCount(int cardsPerPlayerCount, out MatchModeRules modeRules)
        {
            modeRules = null;
            bool isSupported = CardsPerPlayerValidator.TryValidateCardsPerPlayerCount(cardsPerPlayerCount, out _);

            if (isSupported)
            {
                if (cardsPerPlayerCount == ValidationRules.FourCardsPerPlayerCount)
                {
                    modeRules = new MatchModeRules(
                        cardsPerPlayerCount,
                        SingleFatalCatCount,
                        ShortMatchChallengesToWin,
                        FourCardsWinnerBonusPoints,
                        FourCardsNonWinnerBonusPoints);
                }
                else if (cardsPerPlayerCount == ValidationRules.SixCardsPerPlayerCount)
                {
                    modeRules = new MatchModeRules(
                        cardsPerPlayerCount,
                        SingleFatalCatCount,
                        ShortMatchChallengesToWin,
                        SixCardsWinnerBonusPoints,
                        SixCardsNonWinnerBonusPoints);
                }
                else
                {
                    modeRules = new MatchModeRules(
                        cardsPerPlayerCount,
                        DoubleFatalCatCount,
                        LongMatchChallengesToWin,
                        EightCardsWinnerBonusPoints,
                        EightCardsNonWinnerBonusPoints);
                }
            }

            return isSupported;
        }
    }
}
