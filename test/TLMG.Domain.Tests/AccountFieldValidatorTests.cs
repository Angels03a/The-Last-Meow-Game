using Xunit;

using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class AccountFieldValidatorTests
    {
        private const int MinimumLength = 3;
        private const int MaximumLength = 5;

        [Theory]
        [InlineData(0, false)]
        [InlineData(MinimumLength - 1, false)]
        [InlineData(MinimumLength, true)]
        [InlineData(MaximumLength, true)]
        [InlineData(MaximumLength + 1, false)]
        public void IsLengthInRange_AtBoundaries_IsInclusive(int length, bool expectedIsInRange)
        {
            string text = new string('a', length);

            bool isInRange = AccountFieldValidator.IsLengthInRange(text, MinimumLength, MaximumLength);

            Assert.Equal(expectedIsInRange, isInRange);
        }

        [Fact]
        public void IsLengthInRange_WithNullText_ReturnsFalse()
        {
            string text = null;

            bool isInRange = AccountFieldValidator.IsLengthInRange(text, MinimumLength, MaximumLength);

            Assert.False(isInRange);
        }

        [Theory]
        [InlineData("  Player@Example.TEST  ", "player@example.test")]
        [InlineData("player@example.test", "player@example.test")]
        [InlineData("\tPLAYER@EXAMPLE.TEST\n", "player@example.test")]
        [InlineData("", "")]
        [InlineData("   ", "")]
        public void NormalizeEmail_WithText_ReturnsTrimmedLowercaseEmail(string email, string expectedEmail)
        {
            string normalizedEmail = AccountFieldValidator.NormalizeEmail(email);

            Assert.Equal(expectedEmail, normalizedEmail);
        }

        [Fact]
        public void NormalizeEmail_WithNull_ReturnsNull()
        {
            string email = null;

            string normalizedEmail = AccountFieldValidator.NormalizeEmail(email);

            Assert.Null(normalizedEmail);
        }
    }
}
