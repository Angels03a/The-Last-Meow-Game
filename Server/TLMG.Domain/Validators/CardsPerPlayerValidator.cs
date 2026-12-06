using TLMG.Domain.Constants;

namespace TLMG.Domain.Validators
{
    public static class CardsPerPlayerValidator
    {
        public static bool TryValidateCardsPerPlayerCount(int cardsPerPlayerCount, out string errorKey)
        {
            bool isSupported = IsFourOrSixCards(cardsPerPlayerCount)
                || cardsPerPlayerCount == ValidationRules.EightCardsPerPlayerCount;
            errorKey = string.Empty;

            if (!isSupported)
            {
                errorKey = ErrorKeys.Lobby.CardsPerPlayerNotValid;
            }

            return isSupported;
        }

        private static bool IsFourOrSixCards(int cardsPerPlayerCount)
        {
            return cardsPerPlayerCount == ValidationRules.FourCardsPerPlayerCount
                || cardsPerPlayerCount == ValidationRules.SixCardsPerPlayerCount;
        }
    }
}