using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class PlayerLogInValidatorTests
    {
        private const string ValidEmail = "player@example.test";
        private const string AnyPassword = "x";

        [Fact]
        public void TryValidateLogIn_WithValidFields_ReturnsEmpty()
        {
            PlayerLogin playerLogIn = new PlayerLogin { Email = ValidEmail, Password = AnyPassword };

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Fact]
        public void TryValidateLogIn_WithNullRequest_ReturnsIncompleteFieldsError()
        {
            PlayerLogin playerLogIn = null;

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Login.IncompleteFields, errorKey);
        }

        [Theory]
        [InlineData(null, AnyPassword)]
        [InlineData("", AnyPassword)]
        [InlineData("   ", AnyPassword)]
        [InlineData(ValidEmail, null)]
        [InlineData(ValidEmail, "")]
        [InlineData(ValidEmail, "   ")]
        [InlineData(null, null)]
        public void TryValidateLogIn_WithMissingOrBlankField_ReturnsIncompleteFieldsError(string email, string password)
        {
            PlayerLogin playerLogIn = new PlayerLogin { Email = email, Password = password };

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Login.IncompleteFields, errorKey);
        }

        [Theory]
        [InlineData("abcdef")]
        [InlineData("abcde@example.test")]
        [InlineData("abc_def@example.test")]
        [InlineData("abcdef@example")]
        public void TryValidateLogIn_WithInvalidEmailFormat_ReturnsEmailFormatError(string email)
        {
            PlayerLogin playerLogIn = new PlayerLogin { Email = email, Password = AnyPassword };

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Login.EmailFormat, errorKey);
        }

        [Fact]
        public void TryValidateLogIn_WithInvalidEmailAndMissingPassword_ReportsIncompleteFieldsFirst()
        {
            PlayerLogin playerLogIn = new PlayerLogin { Email = "abcdef", Password = string.Empty };

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Login.IncompleteFields, errorKey);
        }

        [Fact]
        public void TryValidateLogIn_WithPasswordThatBreaksThePolicy_DoesNotRejectIt()
        {
            PlayerLogin playerLogIn = new PlayerLogin { Email = ValidEmail, Password = "short" };

            bool isValid = PlayerLogInValidator.TryValidateLogIn(playerLogIn, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }
    }
}
