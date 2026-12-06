using TLMG.Client.Constants;
using TLMG.Client.Validation;
using Xunit;

namespace TLMG.Client.Tests
{
    public class InputValidatorTests
    {
        [Theory]
        [InlineData("abc")]
        [InlineData("  Player_123  ")]
        [InlineData("abcdefghijkl")]
        public void TryValidateNickname_ValidInput_ReturnsSuccess(string input)
        {
            bool isValid = InputValidator.TryValidateNickname(input, out string errorKey);
            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null, "CreateAccount_NicknameFormatError")]
        [InlineData("ab", "CreateAccount_NicknameFormatError")]
        [InlineData("abcdefghijklm", "CreateAccount_NicknameFormatError")]
        [InlineData("hello!", "CreateAccount_NicknameFormatError")]
        [InlineData("Admin123", "CreateAccount_NicknameOffensiveError")]
        public void TryValidateNickname_InvalidInput_ReturnsError(string input, string expected)
        {
            bool isValid = InputValidator.TryValidateNickname(input, out string errorKey);
            Assert.False(isValid);
            Assert.Equal(expected, errorKey);
        }

        [Theory]
        [InlineData("user@gmail.com")]
        [InlineData(" user@OUTLOOK.COM ")]
        [InlineData("a@estudiantes.uv.mx")]
        public void TryValidateEmail_AllowedAddress_ReturnsSuccess(string input)
        {
            bool isValid = InputValidator.TryValidateEmail(input, "Login", out string errorKey);
            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null, "Login_EmailRequiredError")]
        [InlineData("  ", "Login_EmailRequiredError")]
        [InlineData("a+b@gmail.com", "Login_EmailCharactersError")]
        [InlineData("abc", "Login_EmailFormatError")]
        [InlineData("a@example.com", "Login_EmailDomainError")]
        public void TryValidateEmail_InvalidAddress_ReturnsError(string input, string expected)
        {
            bool isValid = InputValidator.TryValidateEmail(input, "Login", out string errorKey);
            Assert.False(isValid);
            Assert.Equal(expected, errorKey);
        }

        [Theory]
        [InlineData(" hola ", "hola")]
        [InlineData("¿Qué, tal?", "¿Qué, tal?")]
        public void TryValidateChatMessage_AllowedText_ReturnsTrimmedText(string input, string expected)
        {
            bool isValid = InputValidator.TryValidateChatMessage(input, out string trimmed, out string errorKey);
            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
            Assert.Equal(expected, trimmed);
        }

        [Theory]
        [InlineData(null, "Lobby_ChatEmptyError")]
        [InlineData("  ", "Lobby_ChatEmptyError")]
        [InlineData("hola!", "Lobby_ChatCharactersError")]
        public void TryValidateChatMessage_InvalidText_ReturnsError(string input, string expected)
        {
            bool isValid = InputValidator.TryValidateChatMessage(input, out string trimmed, out string errorKey);
            Assert.False(isValid);
            Assert.Equal(expected, errorKey);
        }

        [Theory]
        [InlineData(ValidationConstants.ChatMessageMaximumLength, true)]
        [InlineData(ValidationConstants.ChatMessageMaximumLength + 1, false)]
        public void TryValidateChatMessage_LengthBoundary_ReturnsExpectedResult(int length, bool isValidExpected)
        {
            string input = new string('a', length);
            bool isValid = InputValidator.TryValidateChatMessage(input, out string trimmed, out string errorKey);
            Assert.Equal(isValidExpected, isValid);
            if (isValidExpected)
            {
                Assert.Equal(string.Empty, errorKey);
            }
            else
            {
                Assert.Equal("Lobby_ChatTooLongError", errorKey);
            }
            Assert.Equal(input, trimmed);
        }

        [Theory]
        [InlineData(null, ValidationInputType.Nickname, false)]
        [InlineData("", ValidationInputType.Nickname, true)]
        [InlineData("ab_1", ValidationInputType.Nickname, true)]
        [InlineData("ab!", ValidationInputType.Nickname, false)]
        [InlineData("a@b.com", ValidationInputType.Email, true)]
        [InlineData("a+b", ValidationInputType.Email, false)]
        [InlineData("1", ValidationInputType.DigitsOnly, true)]
        [InlineData("12", ValidationInputType.DigitsOnly, false)]
        [InlineData("a", ValidationInputType.DigitsOnly, false)]
        [InlineData("hi!", ValidationInputType.ChatMessage, false)]
        [InlineData("hello\nworld", ValidationInputType.ReportComment, true)]
        [InlineData("hello\tworld", ValidationInputType.PasswordVisible, false)]
        [InlineData("anything!", ValidationInputType.None, true)]
        public void CanAcceptTextInput_Inputs_ReturnsExpectedResult(
            string input, ValidationInputType inputType, bool isExpected)
        {
            Assert.Equal(isExpected, InputValidator.CanAcceptTextInput(input, inputType));
        }

        [Theory]
        [InlineData(ValidationInputType.Nickname, ValidationConstants.NicknameMaximumLength)]
        [InlineData(ValidationInputType.Email, ValidationConstants.EmailMaximumLength)]
        [InlineData(ValidationInputType.PasswordVisible, ValidationConstants.PasswordMaximumLength)]
        [InlineData(ValidationInputType.ChatMessage, ValidationConstants.ChatMessageMaximumLength)]
        [InlineData(ValidationInputType.ReportComment, ValidationConstants.ReportCommentMaximumLength)]
        public void CanAcceptTextInput_LengthBoundary_EnforcesMaximum(ValidationInputType type, int maximum)
        {
            Assert.True(InputValidator.CanAcceptTextInput(new string('a', maximum), type));
            Assert.False(InputValidator.CanAcceptTextInput(new string('a', maximum + 1), type));
        }

        [Theory]
        [InlineData(null, 0)]
        [InlineData("", 0)]
        [InlineData("a", 1)]
        [InlineData("Ab1!", 4)]
        [InlineData("Abcdefghij1!", 5)]
        public void CalculatePasswordStrength_Input_ReturnsScore(string input, int expected)
        {
            Assert.Equal(expected, InputValidator.CalculatePasswordStrength(input));
        }

        [Theory]
        [InlineData("Abcdefghij1!", true)]
        [InlineData("Abcdefghi1!", false)]
        [InlineData("abcdefghijkl", false)]
        [InlineData(null, false)]
        public void MeetsPasswordPolicy_Input_ReturnsExpectedResult(string input, bool isExpected)
        {
            Assert.Equal(isExpected, InputValidator.MeetsPasswordPolicy(input));
        }

        [Fact]
        public void MeetsPasswordPolicy_LengthBoundary_EnforcesMaximum()
        {
            string prefix = "Aa1!";
            string maximum = prefix + new string('a', ValidationConstants.PasswordMaximumLength - prefix.Length);
            Assert.True(InputValidator.MeetsPasswordPolicy(maximum));
            Assert.False(InputValidator.MeetsPasswordPolicy(maximum + "a"));
        }

        [Theory]
        [InlineData(null, null, true)]
        [InlineData("", "", true)]
        [InlineData("abc", "abc", true)]
        [InlineData("abc", "ABC", false)]
        [InlineData(null, "", false)]
        public void DoPasswordsMatch_Inputs_ReturnsEquality(string password, string confirmation, bool isExpected)
        {
            Assert.Equal(isExpected, InputValidator.DoPasswordsMatch(password, confirmation));
        }

        [Theory]
        [InlineData("123456", true)]
        [InlineData("000000", true)]
        [InlineData("12345", false)]
        [InlineData("1234567", false)]
        [InlineData("12345a", false)]
        [InlineData(null, false)]
        [InlineData("", false)]
        public void IsValidVerificationCode_Input_ReturnsExpectedResult(string input, bool isExpected)
        {
            Assert.Equal(isExpected, InputValidator.IsValidVerificationCode(input));
        }
    }
}
