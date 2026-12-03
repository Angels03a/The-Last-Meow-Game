using TLMG.Domain.Constants;

namespace TLMG.Domain.Validators
{
    public static class CardsPerPlayerValidator
    {
        public static bool TryValidateCardsPerPlayerCount(int cardsPerPlayerCount, out string errorKey)
        {
            bool isSupported = cardsPerPlayerCount == ValidationRules.FourCardsPerPlayerCount
                || cardsPerPlayerCount == ValidationRules.SixCardsPerPlayerCount
                || cardsPerPlayerCount == ValidationRules.EightCardsPerPlayerCount;
            errorKey = string.Empty;

            if (!isSupported)
            {
                errorKey = ErrorKeys.Lobby.CardsPerPlayerNotValid;
            }

            return isSupported;
        }

        public static string ValidateCardsPerPlayerCount(int cardsPerPlayerCount)
        {
            string errorKey;
            bool isSupported = TryValidateCardsPerPlayerCount(cardsPerPlayerCount, out errorKey);

            if (isSupported)
            {
                errorKey = null;
            }

            return errorKey;
        }
    }
}