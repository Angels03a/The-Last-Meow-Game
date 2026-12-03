using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class CardsPerPlayerValidatorTests
    {
        [Theory]
        [InlineData(4)]
        [InlineData(6)]
        [InlineData(8)]
        public void TryValidateCardsPerPlayerCount_WithSupportedMode_ReturnsSuccess(int cardsPerPlayerCount)
        {
            string errorKey;
            bool isValid = CardsPerPlayerValidator.TryValidateCardsPerPlayerCount(cardsPerPlayerCount, out errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(int.MinValue)]
        [InlineData(-4)]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(9)]
        [InlineData(10)]
        [InlineData(48)]
        [InlineData(int.MaxValue)]
        public void TryValidateCardsPerPlayerCount_WithUnsupportedValue_ReturnsCardsPerPlayerNotValidError(
            int cardsPerPlayerCount)
        {
            string errorKey;
            bool isValid = CardsPerPlayerValidator.TryValidateCardsPerPlayerCount(cardsPerPlayerCount, out errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.CardsPerPlayerNotValid, errorKey);
        }
    }
}