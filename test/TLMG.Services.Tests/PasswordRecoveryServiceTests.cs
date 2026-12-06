using System.Collections.Generic;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;
using TLMG.Services.Utilities;

namespace TLMG.Services.Tests
{
    public class PasswordRecoveryServiceTests
    {
        private const string Email = "player@example.com";
        private const string CultureCode = "en-US";
        private const string PlainCode = "123456";
        private const string PlainCodeHash = "8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92";
        private const string NewPassword = "Brandnew12!x";
        private const int PlayerUserId = 7;

        private readonly PasswordHasher _hasher = new PasswordHasher();
        private readonly PlayerRepositoryStub _players = new PlayerRepositoryStub();
        private readonly VerificationCodeRepositoryStub _codes = new VerificationCodeRepositoryStub();
        private readonly PasswordRepositoryDouble _passwords = new PasswordRepositoryDouble();

        public PasswordRecoveryServiceTests()
        {
            _players.Credentials = new PlayerCredentials
            {
                Status = CredentialsLookupStatus.Found,
                UserId = PlayerUserId
            };
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        [InlineData("a@b")]
        public void RequestResetCode_WithInvalidEmail_RejectsWithEmailFormatWithoutLookingUpTheAccount(string email)
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.RequestResetCode(email, CultureCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.EmailFormat, result.ErrorKey);
            Assert.Empty(_players.LookedUpEmails);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void RequestResetCode_WithUnknownEmail_ReturnsSuccessSoItDoesNotRevealTheAccount()
        {
            PasswordRecoveryService service = CreateService();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };

            OperationResult result = service.RequestResetCode(Email, CultureCode);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void RequestResetCode_WithEmailInMixedCaseAndSpaces_LooksUpTheNormalizedEmail()
        {
            PasswordRecoveryService service = CreateService();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };

            service.RequestResetCode("  Player@Example.COM ", CultureCode);

            Assert.Equal(new[] { Email }, _players.LookedUpEmails);
        }

        [Fact]
        public void RequestResetCode_WhenTheAccountLookupFails_RejectsWithDataModelError()
        {
            PasswordRecoveryService service = CreateService();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };

            OperationResult result = service.RequestResetCode(Email, CultureCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.DataModel, result.ErrorKey);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void RequestResetCode_WhenTheCodeCannotBeSaved_RejectsWithDataModelError()
        {
            PasswordRecoveryService service = CreateService();
            _codes.IsCodeSaveSuccessful = false;

            OperationResult result = service.RequestResetCode(Email, CultureCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.DataModel, result.ErrorKey);
            Assert.Single(_codes.SavedCodes);
        }

        [Theory]
        [InlineData(null, PlainCode)]
        [InlineData("", PlainCode)]
        [InlineData("   ", PlainCode)]
        [InlineData(Email, null)]
        [InlineData(Email, "")]
        [InlineData(Email, "   ")]
        public void VerifyResetCode_WithMissingEmailOrCode_RejectsWithIncorrectCodeWithoutLookup(
            string email,
            string verificationCode)
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.VerifyResetCode(email, verificationCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Verification.IncorrectCode, result.ErrorKey);
            Assert.Empty(_players.LookedUpEmails);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void VerifyResetCode_WithEmailAndCodeWithExtraSpaces_ValidatesTheNormalizedEmailAndTrimmedCode()
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.VerifyResetCode("  Player@Example.COM ", " 123456 ");

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(new[] { Email }, _players.LookedUpEmails);
            VerificationCodeRecord validated = Assert.Single(_codes.ValidatedCodes);
            Assert.Equal(PlayerUserId, validated.UserId);
            Assert.Equal(PlainCodeHash, validated.CodeHash);
        }

        [Theory]
        [InlineData(VerificationCodeStatus.Invalid, ErrorKeys.Verification.IncorrectCode)]
        [InlineData(VerificationCodeStatus.TooManyAttempts, ErrorKeys.Verification.AttemptsExhausted)]
        [InlineData(VerificationCodeStatus.Expired, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(VerificationCodeStatus.NoActiveCode, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(VerificationCodeStatus.UnexpectedError, ErrorKeys.Password.DataModel)]
        [InlineData((VerificationCodeStatus)999, ErrorKeys.Password.DataModel)]
        public void VerifyResetCode_WhenTheDatabaseRejectsTheCode_ReturnsTheMatchingError(
            VerificationCodeStatus status,
            string expectedErrorKey)
        {
            PasswordRecoveryService service = CreateService();
            _codes.ValidationResultToReturn = new VerificationCodeValidationResult { Status = status };

            OperationResult result = service.VerifyResetCode(Email, PlainCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
        }

        [Fact]
        public void VerifyResetCode_WithUnknownEmail_ReportsAnExpiredCodeWithoutValidating()
        {
            PasswordRecoveryService service = CreateService();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };

            OperationResult result = service.VerifyResetCode(Email, PlainCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Verification.ExpiredCode, result.ErrorKey);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void VerifyResetCode_WhenTheAccountLookupFails_RejectsWithDataModelError()
        {
            PasswordRecoveryService service = CreateService();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };

            OperationResult result = service.VerifyResetCode(Email, PlainCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.DataModel, result.ErrorKey);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void VerifyResetCode_WhenValidationResultIsNull_RejectsWithDataModelError()
        {
            PasswordRecoveryService service = CreateService();
            _codes.ValidationResultToReturn = null;

            OperationResult result = service.VerifyResetCode(Email, PlainCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.DataModel, result.ErrorKey);
        }

        [Fact]
        public void ResetPassword_WithNullRequest_RejectsWithUnexpectedErrorWithoutWriting()
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.ResetPassword(null);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, result.ErrorKey);
            Assert.Empty(_passwords.Resets);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Short1!")]
        [InlineData("alllowercase12!")]
        [InlineData("NoSpecialChars123")]
        public void ResetPassword_WithPasswordThatBreaksThePolicy_RejectsWithPolicyErrorWithoutWriting(
            string newPassword)
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.ResetPassword(CreateRequest(Email, PlainCode, newPassword));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.PolicyNotMet, result.ErrorKey);
            Assert.Empty(_passwords.Resets);
        }

        [Fact]
        public void ResetPassword_WithWeakPasswordAndMissingCode_ReportsThePolicyErrorFirst()
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.ResetPassword(CreateRequest(Email, null, "Short1!"));

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Password.PolicyNotMet, result.ErrorKey);
        }

        [Theory]
        [InlineData(null, PlainCode)]
        [InlineData("", PlainCode)]
        [InlineData("   ", PlainCode)]
        [InlineData(Email, null)]
        [InlineData(Email, "")]
        [InlineData(Email, "   ")]
        public void ResetPassword_WithMissingEmailOrCode_RejectsWithExpiredCodeWithoutWriting(
            string email,
            string verificationCode)
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.ResetPassword(CreateRequest(email, verificationCode, NewPassword));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Verification.ExpiredCode, result.ErrorKey);
            Assert.Empty(_passwords.Resets);
        }

        [Fact]
        public void ResetPassword_WithValidRequest_WritesTheHashOfTheNewPasswordForTheVerifiedCode()
        {
            PasswordRecoveryService service = CreateService();

            OperationResult result = service.ResetPassword(CreateRequest(Email, PlainCode, NewPassword));

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            PasswordRepositoryDouble.ResetCall call = Assert.Single(_passwords.Resets);
            Assert.Equal(Email, call.Email);
            Assert.Equal(PlainCodeHash, call.CodeHash);
            Assert.NotEqual(NewPassword, call.NewPasswordHash);
            Assert.True(_hasher.VerifyPassword(NewPassword, call.NewPasswordHash));
        }

        [Fact]
        public void ResetPassword_WithEmailInMixedCaseAndCodeWithSpaces_WritesTheNormalizedEmailAndTrimmedCodeHash()
        {
            PasswordRecoveryService service = CreateService();

            service.ResetPassword(CreateRequest("  Player@Example.COM ", " 123456 ", NewPassword));

            PasswordRepositoryDouble.ResetCall call = Assert.Single(_passwords.Resets);
            Assert.Equal(Email, call.Email);
            Assert.Equal(PlainCodeHash, call.CodeHash);
        }

        [Theory]
        [InlineData(PasswordResetStatus.NoVerifiedCode, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(PasswordResetStatus.UserNotFound, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(PasswordResetStatus.DataFailure, ErrorKeys.Password.DataModel)]
        [InlineData((PasswordResetStatus)999, ErrorKeys.Password.DataModel)]
        public void ResetPassword_WhenTheDatabaseRejectsTheReset_ReturnsTheMatchingError(
            PasswordResetStatus resetStatus,
            string expectedErrorKey)
        {
            PasswordRecoveryService service = CreateService();
            _passwords.ResetStatus = resetStatus;

            OperationResult result = service.ResetPassword(CreateRequest(Email, PlainCode, NewPassword));

            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
            Assert.Single(_passwords.Resets);
        }

        private PasswordRecoveryService CreateService()
        {
            PasswordResetDispatcher dispatcher = new PasswordResetDispatcher(
                new VerificationCodeStore(_codes),
                null,
                _players);

            return new PasswordRecoveryService(_passwords, _hasher, dispatcher);
        }

        private static PasswordReset CreateRequest(
            string email,
            string verificationCode,
            string newPassword)
        {
            return new PasswordReset
            {
                Email = email,
                VerificationCode = verificationCode,
                NewPassword = newPassword
            };
        }

        private sealed class PasswordRepositoryDouble : IPasswordRepository
        {
            internal PasswordResetStatus ResetStatus { get; set; } = PasswordResetStatus.Reset;

            internal List<ResetCall> Resets { get; } = new List<ResetCall>();

            public PasswordHashLookup FindPasswordHashByUserId(int userId)
            {
                throw new System.NotSupportedException("Password changes are outside this class.");
            }

            public PasswordChangeStatus ChangePassword(int userId, string currentHash, string newHash)
            {
                throw new System.NotSupportedException("Password changes are outside this class.");
            }

            public PasswordResetStatus ResetPasswordWithVerifiedCode(
                string email,
                string codeHash,
                string newPasswordHash)
            {
                Resets.Add(new ResetCall(email, codeHash, newPasswordHash));

                return ResetStatus;
            }

            internal sealed class ResetCall
            {
                internal ResetCall(string email, string codeHash, string newPasswordHash)
                {
                    Email = email;
                    CodeHash = codeHash;
                    NewPasswordHash = newPasswordHash;
                }

                internal string Email { get; }

                internal string CodeHash { get; }

                internal string NewPasswordHash { get; }
            }
        }
    }
}
