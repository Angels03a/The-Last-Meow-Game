using Xunit;

using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;
using TLMG.Services.Utilities;

namespace TLMG.Services.Tests
{
    public class PasswordResetDispatcherTests
    {
        private const string Email = "player@example.com";
        private const string CultureCode = "en-US";
        private const string PlainCode = "123456";
        private const int PlayerUserId = 7;

        private readonly PlayerRepositoryStub _players = new PlayerRepositoryStub();
        private readonly VerificationCodeRepositoryStub _codes = new VerificationCodeRepositoryStub();

        [Fact]
        public void SendResetCode_WhenTheAccountDoesNotExist_ReturnsTrueAndStoresNoCode()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };

            bool wasHandled = dispatcher.SendResetCode(Email, CultureCode);

            Assert.True(wasHandled);
            Assert.Equal(new[] { Email }, _players.LookedUpEmails);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void SendResetCode_WhenTheLookupFails_ReturnsFalseAndStoresNoCode()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };

            bool wasHandled = dispatcher.SendResetCode(Email, CultureCode);

            Assert.False(wasHandled);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void SendResetCode_WhenLookupIsNull_RejectsWithoutSaving()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = null;

            bool wasCodeSent = dispatcher.SendResetCode(Email, CultureCode);

            Assert.False(wasCodeSent);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void SendResetCode_WhenLookupStatusIsUnknown_RejectsWithoutSaving()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials { Status = (CredentialsLookupStatus)999 };

            bool wasCodeSent = dispatcher.SendResetCode(Email, CultureCode);

            Assert.False(wasCodeSent);
            Assert.Empty(_codes.SavedCodes);
        }

        [Fact]
        public void ValidateResetCode_WhenLookupIsNull_ReportsUnexpectedError()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = null;

            VerificationCodeValidationResult result = dispatcher.ValidateResetCode(Email, PlainCode);

            Assert.Equal(VerificationCodeStatus.UnexpectedError, result.Status);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void SendResetCode_WhenTheCodeCannotBeSaved_ReturnsFalseWithoutSendingAnEmail()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials
            {
                Status = CredentialsLookupStatus.Found,
                UserId = PlayerUserId
            };
            _codes.IsCodeSaveSuccessful = false;

            bool wasHandled = dispatcher.SendResetCode(Email, CultureCode);

            Assert.False(wasHandled);
            VerificationCodeRecord savedCode = Assert.Single(_codes.SavedCodes);
            Assert.Equal(PlayerUserId, savedCode.UserId);
            Assert.Equal(VerificationCodeType.PasswordReset, savedCode.Type);
        }

        [Fact]
        public void SendResetCode_WithoutEmailService_ReturnsFalseAfterSavingTheCode()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials
            {
                Status = CredentialsLookupStatus.Found,
                UserId = PlayerUserId
            };

            bool wasHandled = dispatcher.SendResetCode(Email, CultureCode);

            Assert.False(wasHandled);
            Assert.Equal(Email, Assert.Single(_players.LookedUpEmails));
            VerificationCodeRecord savedCode = Assert.Single(_codes.SavedCodes);
            Assert.Equal(PlayerUserId, savedCode.UserId);
            Assert.Equal(VerificationCodeType.PasswordReset, savedCode.Type);
        }

        [Fact]
        public void ValidateResetCode_WhenTheAccountDoesNotExist_ReportsNoActiveCodeWithoutValidating()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };

            VerificationCodeValidationResult result = dispatcher.ValidateResetCode(Email, PlainCode);

            Assert.Equal(VerificationCodeStatus.NoActiveCode, result.Status);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void ValidateResetCode_WhenTheLookupFails_ReportsUnexpectedErrorWithoutValidating()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };

            VerificationCodeValidationResult result = dispatcher.ValidateResetCode(Email, PlainCode);

            Assert.Equal(VerificationCodeStatus.UnexpectedError, result.Status);
            Assert.Empty(_codes.ValidatedCodes);
        }

        [Fact]
        public void ValidateResetCode_WhenTheAccountExists_ReturnsTheDatabaseResultForThatUser()
        {
            PasswordResetDispatcher dispatcher = CreateDispatcher();
            _players.Credentials = new PlayerCredentials
            {
                Status = CredentialsLookupStatus.Found,
                UserId = PlayerUserId
            };
            _codes.ValidationResultToReturn = new VerificationCodeValidationResult
            {
                Status = VerificationCodeStatus.Invalid,
                AttemptsFailed = 2
            };

            VerificationCodeValidationResult result = dispatcher.ValidateResetCode(Email, PlainCode);

            Assert.Same(_codes.ValidationResultToReturn, result);
            VerificationCodeRecord validated = Assert.Single(_codes.ValidatedCodes);
            Assert.Equal(PlayerUserId, validated.UserId);
            Assert.Equal(VerificationCodeType.PasswordReset, validated.Type);
        }

        private PasswordResetDispatcher CreateDispatcher()
        {
            return new PasswordResetDispatcher(new VerificationCodeStore(_codes), null, _players);
        }
    }
}
