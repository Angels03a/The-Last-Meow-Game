using TLMG.Domain.Constants;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Engine
{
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

        public int CardsPerPlayerCount { get; }

        public int FatalCatCount { get; }

        public int SafeCardCount => CardsPerPlayerCount - FatalCatCount;

        public int SuccessfulChallengesToWin { get; }

        public int WinnerBonusPoints { get; }

        public int NonWinnerBonusPoints { get; }

        public bool CanGrantExtraLife => CardsPerPlayerCount == ValidationRules.EightCardsPerPlayerCount;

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
