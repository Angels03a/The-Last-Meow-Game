using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class PlayerAccountRegistrationValidatorTests
    {
        private const int NicknameIndex = 0;
        private const int EmailIndex = 1;
        private const int PasswordIndex = 2;
        private const string ValidNickname = "Player";
        private const string ValidEmail = "player@example.test";
        private const string ValidPassword = "Synthetic12!";
        private const string EmailDomain = "@example.test";
        private const string ShortEmailDomain = ".c";
        private const string PasswordPrefix = "Aa1!";
        private const int MinimumNicknameLength = 3;
        private const int MaximumNicknameLength = 12;
        private const int MinimumPasswordLength = 12;
        private const int MaximumPasswordLength = 128;
        private const int MaximumEmailLength = 254;
        private const int MaximumEmailLocalPartLength = 30;
        private const int MinimumEmailLocalPartLength = 6;
        private const int AtSignLength = 1;

        public static TheoryData<string[], bool, string> WithOneInvalidFieldCases =>
            new TheoryData<string[], bool, string>
            {
                { new string[] { null, ValidEmail, ValidPassword },
                    true, ErrorKeys.CreateAccount.NicknameFormat },
                { new string[] { "ab", ValidEmail, ValidPassword },
                    true, ErrorKeys.CreateAccount.NicknameFormat },
                { new string[] { ValidNickname, null, ValidPassword },
                    true, ErrorKeys.CreateAccount.EmailFormat },
                { new string[] { ValidNickname, "abcde@example.test", ValidPassword },
                    true, ErrorKeys.CreateAccount.EmailFormat },
                { new string[] { ValidNickname, ValidEmail, null },
                    true, ErrorKeys.CreateAccount.PasswordPolicy },
                { new string[] { ValidNickname, ValidEmail, "Short1!" },
                    true, ErrorKeys.CreateAccount.PasswordPolicy },
                { new string[] { ValidNickname, ValidEmail, ValidPassword },
                    false, ErrorKeys.CreateAccount.Terms }
            };

        public static TheoryData<string[], bool, string> WithSeveralInvalidFieldsCases =>
            new TheoryData<string[], bool, string>
            {
                { new string[] { "ab", "abcde@example.test", "Short1!" },
                    false, ErrorKeys.CreateAccount.NicknameFormat },
                { new string[] { ValidNickname, "abcde@example.test", "Short1!" },
                    false, ErrorKeys.CreateAccount.EmailFormat },
                { new string[] { ValidNickname, ValidEmail, "Short1!" },
                    false, ErrorKeys.CreateAccount.PasswordPolicy }
            };

        [Theory]
        [InlineData("abc")]
        [InlineData("abcdefghijkl")]
        [InlineData("Cat_1")]
        [InlineData("___")]
        [InlineData("123")]
        [InlineData("ABC")]
        public void TryValidateNickname_WithAllowedCharactersWithinRange_ReturnsEmpty(string nickname)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidateNickname(
                nickname, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("ab")]
        [InlineData("abcdefghijklm")]
        [InlineData("Cat One")]
        [InlineData("Gatñ")]
        [InlineData("Cat!")]
        [InlineData("Cat-1")]
        [InlineData("Cat.1")]
        [InlineData("Cat\n")]
        [InlineData(" Cat")]
        public void TryValidateNickname_WithInvalidNickname_ReturnsNicknameFormatError(string nickname)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidateNickname(
                nickname, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.CreateAccount.NicknameFormat, errorKey);
        }

        [Theory]
        [InlineData(MinimumNicknameLength - 1, false, ErrorKeys.CreateAccount.NicknameFormat)]
        [InlineData(MinimumNicknameLength, true, "")]
        [InlineData(MaximumNicknameLength, true, "")]
        [InlineData(MaximumNicknameLength + 1, false, ErrorKeys.CreateAccount.NicknameFormat)]
        public void TryValidateNickname_AtLengthBoundary_AcceptsOnlyTheRange(
            int length, bool isValidityExpected, string expectedErrorKey)
        {
            string nickname = new string('n', length);

            bool isValid = PlayerAccountRegistrationValidator.TryValidateNickname(
                nickname, out string errorKey);

            Assert.Equal(isValidityExpected, isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Theory]
        [InlineData("abcdef@example.test")]
        [InlineData("ABCDEF@example.test")]
        [InlineData("abc.def@example.test")]
        [InlineData("abc123@example.test")]
        [InlineData("abcdef@sub.example.test")]
        [InlineData("abcdef@a.b")]
        public void TryValidateEmail_WithValidFormat_ReturnsEmpty(string email)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidateEmail(
                email, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abcdef")]
        [InlineData("abcdef@")]
        [InlineData("@example.test")]
        [InlineData("abcdef@@example.test")]
        [InlineData("abcdef@example")]
        [InlineData("abcdef@.test")]
        [InlineData("abcdef@example.")]
        [InlineData("abc_def@example.test")]
        [InlineData("abc-def@example.test")]
        [InlineData("abcdef @example.test")]
        [InlineData("abcdef@exam ple.test")]
        [InlineData("abcdef@example.test\n")]
        [InlineData(" abcdef@example.test")]
        public void TryValidateEmail_WithInvalidFormat_ReturnsEmailFormatError(string email)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidateEmail(
                email, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.CreateAccount.EmailFormat, errorKey);
        }

        [Theory]
        [InlineData(MinimumEmailLocalPartLength - 1, false, ErrorKeys.CreateAccount.EmailFormat)]
        [InlineData(MinimumEmailLocalPartLength, true, "")]
        [InlineData(MaximumEmailLocalPartLength, true, "")]
        [InlineData(MaximumEmailLocalPartLength + 1, false, ErrorKeys.CreateAccount.EmailFormat)]
        public void TryValidateEmail_AtLocalPartBoundary_AcceptsOnlyTheRange(
            int localPartLength, bool isValidityExpected, string expectedErrorKey)
        {
            string email = new string('a', localPartLength) + EmailDomain;

            bool isValid = PlayerAccountRegistrationValidator.TryValidateEmail(
                email, out string errorKey);

            Assert.Equal(isValidityExpected, isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Theory]
        [InlineData(MaximumEmailLength, true, "")]
        [InlineData(MaximumEmailLength + 1, false, ErrorKeys.CreateAccount.EmailFormat)]
        public void TryValidateEmail_AtTotalLengthBoundary_AcceptsOnlyTheRange(
            int totalLength, bool isValidityExpected, string expectedErrorKey)
        {
            string email = BuildEmailOfLength(totalLength);

            bool isValid = PlayerAccountRegistrationValidator.TryValidateEmail(
                email, out string errorKey);

            Assert.Equal(totalLength, email.Length);

            Assert.Equal(isValidityExpected, isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Theory]
        [InlineData(ValidPassword)]
        [InlineData("Aa1_aaaaaaaa")]
        [InlineData("Ññ1!aaaaaaaa")]
        public void TryValidatePassword_WithAllRequiredCharacterTypes_ReturnsEmpty(string password)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidatePassword(
                password, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("            ")]
        [InlineData("Short1!")]
        [InlineData("synthetic12!")]
        [InlineData("SYNTHETIC12!")]
        [InlineData("Syntheticxx!")]
        [InlineData("Synthetic123")]
        [InlineData("123456789012")]
        [InlineData("!!!!!!!!!!!!")]
        public void TryValidatePassword_WithMissingOrIncompleteCharacterTypes_ReturnsPasswordPolicyError(
            string password)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidatePassword(
                password, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.CreateAccount.PasswordPolicy, errorKey);
        }

        [Theory]
        [InlineData(MinimumPasswordLength - 1, false, ErrorKeys.CreateAccount.PasswordPolicy)]
        [InlineData(MinimumPasswordLength, true, "")]
        [InlineData(MaximumPasswordLength, true, "")]
        [InlineData(MaximumPasswordLength + 1, false, ErrorKeys.CreateAccount.PasswordPolicy)]
        public void TryValidatePassword_AtLengthBoundary_AcceptsOnlyTheRange(
            int length, bool isValidityExpected, string expectedErrorKey)
        {
            string password = PasswordPrefix + new string('x', length - PasswordPrefix.Length);

            bool isValid = PlayerAccountRegistrationValidator.TryValidatePassword(
                password, out string errorKey);

            Assert.Equal(length, password.Length);

            Assert.Equal(isValidityExpected, isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Fact]
        public void TryValidateAccountPlayerRegistration_WithNullRegistration_ReturnsIncompleteFieldsError()
        {
            PlayerRegistration registration = null;

            bool isValid = PlayerAccountRegistrationValidator.TryValidateAccountPlayerRegistration(
                registration, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.CreateAccount.IncompleteFields, errorKey);
        }

        [Fact]
        public void TryValidateAccountPlayerRegistration_WithValidFieldsAndAcceptedTerms_ReturnsEmpty()
        {
            PlayerRegistration registration = CreateRegistration(
                new string[] { ValidNickname, ValidEmail, ValidPassword }, true);

            bool isValid = PlayerAccountRegistrationValidator.TryValidateAccountPlayerRegistration(
                registration, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Theory]
        [MemberData(nameof(WithOneInvalidFieldCases))]
        public void TryValidateAccountPlayerRegistration_WithOneInvalidField_ReturnsThatFieldError(
            string[] accountFields,
            bool hasAcceptedTerms,
            string expectedErrorKey)
        {
            PlayerRegistration registration = CreateRegistration(accountFields, hasAcceptedTerms);

            bool isValid = PlayerAccountRegistrationValidator.TryValidateAccountPlayerRegistration(
                registration, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Theory]
        [MemberData(nameof(WithSeveralInvalidFieldsCases))]
        public void TryValidateAccountPlayerRegistration_WithSeveralInvalidFields_ReportsTheFirstByPrecedence(
            string[] accountFields,
            bool hasAcceptedTerms,
            string expectedErrorKey)
        {
            PlayerRegistration registration = CreateRegistration(accountFields, hasAcceptedTerms);

            bool isValid = PlayerAccountRegistrationValidator.TryValidateAccountPlayerRegistration(
                registration, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(expectedErrorKey, errorKey);
        }

        private static PlayerRegistration CreateRegistration(
            string[] accountFields,
            bool hasAcceptedTerms)
        {
            PlayerRegistration registration = new PlayerRegistration
            {
                Nickname = accountFields[NicknameIndex],
                Email = accountFields[EmailIndex],
                Password = accountFields[PasswordIndex],
                HasAcceptedTerms = hasAcceptedTerms
            };

            return registration;
        }

        private static string BuildEmailOfLength(int totalLength)
        {
            string localPart = new string('a', MaximumEmailLocalPartLength);
            int domainLength = totalLength - localPart.Length - AtSignLength;
            string domain = new string('d', domainLength - ShortEmailDomain.Length) + ShortEmailDomain;

            return localPart + "@" + domain;
        }
    }
}
