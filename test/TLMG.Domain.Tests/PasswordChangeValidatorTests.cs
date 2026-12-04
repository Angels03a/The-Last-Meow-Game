using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class PasswordChangeValidatorTests
    {
        private const string ValidPassword = "Synthetic12!";
        private const string PasswordPrefix = "Aa1!";
        private const int MinimumPasswordLength = 12;
        private const int MaximumPasswordLength = 128;

        [Theory]
        [InlineData(ValidPassword)]
        [InlineData("Aa1_aaaaaaaa")]
        public void TryValidateNewPassword_WithValidPassword_ReturnsEmpty(string newPassword)
        {
            bool isValid = PasswordChangeValidator.TryValidateNewPassword(
                newPassword, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("            ")]
        [InlineData("synthetic12!")]
        [InlineData("SYNTHETIC12!")]
        [InlineData("Syntheticxx!")]
        [InlineData("Synthetic123")]
        public void TryValidateNewPassword_WithMissingOrIncompletePassword_ReturnsPolicyError(string newPassword)
        {
            bool isValid = PasswordChangeValidator.TryValidateNewPassword(
                newPassword, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Password.PolicyNotMet, errorKey);
        }

        [Theory]
        [InlineData(MinimumPasswordLength - 1, false, ErrorKeys.Password.PolicyNotMet)]
        [InlineData(MinimumPasswordLength, true, "")]
        [InlineData(MaximumPasswordLength, true, "")]
        [InlineData(MaximumPasswordLength + 1, false, ErrorKeys.Password.PolicyNotMet)]
        public void TryValidateNewPassword_AtLengthBoundary_AcceptsOnlyTheRange(
            int length, bool isValidityExpected, string expectedErrorKey)
        {
            string newPassword = PasswordPrefix + new string('x', length - PasswordPrefix.Length);

            bool isValid = PasswordChangeValidator.TryValidateNewPassword(
                newPassword, out string errorKey);

            Assert.Equal(isValidityExpected, isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Fact]
        public void TryValidateNewPassword_WithRejectedPassword_UsesTheChangePasswordKeyNotTheRegistrationKey()
        {
            const string ShortPassword = "Short1!";

            bool isValid = PasswordChangeValidator.TryValidateNewPassword(
                ShortPassword, out string errorKey);

            Assert.NotEqual(ErrorKeys.CreateAccount.PasswordPolicy, errorKey);
            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Password.PolicyNotMet, errorKey);
        }
    }
}
