using System;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;
using TLMG.Services.Utilities;

namespace TLMG.Services.Tests
{
    public class PlayerAccountRegistrationServiceTests
    {
        private const string SyntheticPassword = "Synthetic12!";
        private const string SyntheticEmail = "player@example.test";
        private const string PlayerNickname = "Player";
        private const string CultureCode = "es-MX";
        private const int PendingRegistrationMinutes = 5;

        private readonly PlayerRepositoryStub _repository = new PlayerRepositoryStub
        {
            EmailStatus = PlayerExistenceLookupStatus.NotFound,
            NicknameStatus = PlayerExistenceLookupStatus.NotFound
        };

        [Fact]
        public void RequestVerificationCode_StoresNormalizedEmailAndHashedPasswordInPendingRecord()
        {
            VerificationCodeRepositoryStub codes = new VerificationCodeRepositoryStub();
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);
            PlayerAccountRegistration request = CreateRequest(
                PlayerNickname, "  Player@Example.TEST ", SyntheticPassword);

            service.RequestVerificationCode(request, CultureCode);

            PendingRegistrationRecord record = Assert.Single(codes.SavedPendingRegistrations);
            Assert.Equal(SyntheticEmail, record.Email);
            Assert.Equal(PlayerNickname, record.Nickname);
            Assert.True(new PasswordHasher().VerifyPassword(SyntheticPassword, record.PasswordHash));
            Assert.Empty(_repository.CreatedPlayers);
        }

        [Fact]
        public void RequestVerificationCode_WhenThePendingWriteIsConfirmed_SavesTheCodeForTheAssignedPendingId()
        {
            const int AssignedPendingId = 7;
            VerificationCodeRepositoryStub codes = new VerificationCodeRepositoryStub
            {
                IsPendingSaveSuccessful = true,
                PendingIdToAssign = AssignedPendingId
            };
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.CreateAccount.DataModel, result.ErrorKey);
            VerificationCodeRecord savedCode = Assert.Single(codes.SavedCodes);
            Assert.Equal(AssignedPendingId, savedCode.PendingId);
            Assert.Equal(VerificationCodeType.Registration, savedCode.Type);
        }

        [Fact]
        public void RequestVerificationCode_WhenThePendingWriteFails_ReturnsDataModelErrorWithoutSavingTheCode()
        {
            VerificationCodeRepositoryStub codes = new VerificationCodeRepositoryStub
            {
                IsPendingSaveSuccessful = false
            };
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.DataModel);
            Assert.Single(codes.SavedPendingRegistrations);
            Assert.Empty(codes.SavedCodes);
        }

        [Theory]
        [InlineData(null, ErrorKeys.CreateAccount.NicknameFormat)]
        [InlineData("ab", ErrorKeys.CreateAccount.NicknameFormat)]
        public void RequestVerificationCode_WithInvalidNickname_RejectsBeforeAnyLookupOrWrite(
            string nickname,
            string expectedErrorKey)
        {
            PlayerAccountRegistration request = CreateRequest(nickname, SyntheticEmail, SyntheticPassword);

            AssertRejectedBeforeAnyLookup(request, expectedErrorKey);
        }

        [Fact]
        public void RequestVerificationCode_WithInvalidEmail_RejectsBeforeAnyLookupOrWrite()
        {
            PlayerAccountRegistration request = CreateRequest(PlayerNickname, "abcde@example.test", SyntheticPassword);

            AssertRejectedBeforeAnyLookup(request, ErrorKeys.CreateAccount.EmailFormat);
        }

        [Fact]
        public void RequestVerificationCode_WithoutAcceptedTerms_RejectsBeforeAnyLookupOrWrite()
        {
            PlayerAccountRegistration request = CreateValidRequest();
            request.HasAcceptedTerms = false;

            AssertRejectedBeforeAnyLookup(request, ErrorKeys.CreateAccount.Terms);
        }

        [Fact]
        public void RequestVerificationCode_WithNullRequest_RejectsWithIncompleteFields()
        {
            PlayerAccountRegistrationService service = CreateService();

            OperationResult result = service.RequestVerificationCode(null, CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.IncompleteFields);
            Assert.Empty(_repository.LookedUpEmails);
        }

        [Fact]
        public void RequestVerificationCode_WithTakenEmail_RejectsWithoutCheckingTheNicknameOrWriting()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.EmailStatus = PlayerExistenceLookupStatus.Exists;

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.EmailTaken);
            Assert.Equal(new[] { SyntheticEmail }, _repository.LookedUpEmails);
            Assert.Empty(_repository.LookedUpNicknames);
        }

        [Fact]
        public void RequestVerificationCode_WithTakenNickname_RejectsWithoutWriting()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.NicknameStatus = PlayerExistenceLookupStatus.Exists;

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.NicknameTaken);
            Assert.Equal(new[] { PlayerNickname }, _repository.LookedUpNicknames);
        }

        [Fact]
        public void RequestVerificationCode_WithTakenEmailAndNickname_ReportsTheEmail()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.EmailStatus = PlayerExistenceLookupStatus.Exists;
            _repository.NicknameStatus = PlayerExistenceLookupStatus.Exists;

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.EmailTaken);
        }

        [Fact]
        public void RequestVerificationCode_WhenTheEmailLookupFails_RejectsWithDataModelErrorWithoutWriting()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.EmailStatus = PlayerExistenceLookupStatus.DataFailure;

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.DataModel);
            Assert.Empty(_repository.LookedUpNicknames);
        }

        [Fact]
        public void RequestVerificationCode_WhenTheNicknameLookupFails_RejectsWithDataModelErrorWithoutWriting()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.NicknameStatus = PlayerExistenceLookupStatus.DataFailure;

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.DataModel);
        }

        [Theory]
        [InlineData(PlayerCreationStatus.DataFailure)]
        [InlineData((PlayerCreationStatus)999)]
        public void CompleteRegistration_WhenCreationIsNotConfirmed_ReturnsDataModelErrorAndKeepsThePending(
            PlayerCreationStatus creationStatus)
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);
            _repository.CreationStatus = creationStatus;

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.CreateAccount.DataModel, result.ErrorKey);
            AssertSingleCreationAttempt();
            Assert.Single(_repository.LookedUpEmails);
            Assert.Single(_repository.LookedUpNicknames);
            Assert.Empty(codes.DeletedPendingIds);
        }

        [Theory]
        [InlineData(PlayerExistenceLookupStatus.Exists, ErrorKeys.CreateAccount.EmailTaken)]
        [InlineData(PlayerExistenceLookupStatus.DataFailure, ErrorKeys.CreateAccount.DataModel)]
        public void CompleteRegistration_WhenUniquenessRejectsCreation_ResolvesTheEmailCauseFirst(
            PlayerExistenceLookupStatus emailStatus, string expectedErrorKey)
        {
            const int NicknameLookupsBeforeCreation = 1;
            VerificationCodeRepositoryStub codes = CreatePendingCodes();

            OperationResult result = CompleteDuplicateRegistration(codes, emailStatus,
                PlayerExistenceLookupStatus.NotFound);

            AssertUnresolvedDuplicate(result, expectedErrorKey, NicknameLookupsBeforeCreation);
            Assert.Empty(codes.DeletedPendingIds);
        }

        [Theory]
        [InlineData(PlayerExistenceLookupStatus.Exists, ErrorKeys.CreateAccount.NicknameTaken)]
        [InlineData(PlayerExistenceLookupStatus.NotFound, ErrorKeys.CreateAccount.DataModel)]
        public void CompleteRegistration_WhenUniquenessRejectsCreationWithFreeEmail_ResolvesTheNicknameCause(
            PlayerExistenceLookupStatus nicknameStatus, string expectedErrorKey)
        {
            const int NicknameLookupsBeforeAndAfterCreation = 2;
            VerificationCodeRepositoryStub codes = CreatePendingCodes();

            OperationResult result = CompleteDuplicateRegistration(codes, PlayerExistenceLookupStatus.NotFound,
                nicknameStatus);

            AssertUnresolvedDuplicate(result, expectedErrorKey, NicknameLookupsBeforeAndAfterCreation);
            Assert.Empty(codes.DeletedPendingIds);
        }

        [Fact]
        public void ResendVerificationCode_WithoutEmailService_RejectsAfterSavingTheCode()
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.ResendVerificationCode(SyntheticEmail, CultureCode);

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.CreateAccount.DataModel, result.ErrorKey);
            VerificationCodeRecord savedCode = Assert.Single(codes.SavedCodes);
            Assert.Equal(VerificationCodeType.Registration, savedCode.Type);
            Assert.Empty(_repository.CreatedPlayers);
        }

        [Fact]
        public void RequestVerificationCode_WhenHashingFails_ReturnsUnexpectedErrorWithoutWriting()
        {
            PlayerAccountRegistrationService service = new PlayerAccountRegistrationService(
                _repository,
                new FailingPasswordHasherStub(),
                new AccountVerificationDispatcher(
                    new VerificationCodeStore(new VerificationCodeRepositoryStub()), null));

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.Common.Unexpected);
        }

        [Fact]
        public void RequestVerificationCode_WhenTheRepositoryThrows_PropagatesTheExceptionWithoutWriting()
        {
            PlayerAccountRegistrationService service = CreateService();
            _repository.IsLookupExceptionEnabled = true;

            void RequestCode()
            {
                service.RequestVerificationCode(CreateValidRequest(), CultureCode);
            }

            Assert.Throws<InvalidOperationException>(RequestCode);
            Assert.Empty(_repository.CreatedPlayers);
        }

        [Fact]
        public void RequestVerificationCode_WithInvalidRequest_RejectsBeforeAnyLookup()
        {
            PlayerAccountRegistrationService service = CreateService();
            PlayerAccountRegistration request = CreateRequest(PlayerNickname, SyntheticEmail, "Short1!");

            OperationResult result = service.RequestVerificationCode(request, CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.PasswordPolicy);
            Assert.Empty(_repository.LookedUpEmails);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Registration_WhenExistenceStatusIsUnknown_RejectsBeforeCreatingOrSending(bool isEmailUnknown)
        {
            VerificationCodeRepositoryStub codes = new VerificationCodeRepositoryStub();
            AccountVerificationDispatcher dispatcher = new AccountVerificationDispatcher(new VerificationCodeStore(
                codes), null);
            PlayerAccountRegistrationService service = new PlayerAccountRegistrationService(
                _repository, new PasswordHasher(), dispatcher);
            if (isEmailUnknown)
            {
                _repository.EmailStatus = (PlayerExistenceLookupStatus)999;
                _repository.NicknameStatus = PlayerExistenceLookupStatus.NotFound;
            }
            else
            {
                _repository.EmailStatus = PlayerExistenceLookupStatus.NotFound;
                _repository.NicknameStatus = (PlayerExistenceLookupStatus)999;
            }

            OperationResult request = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(request, ErrorKeys.CreateAccount.DataModel);
            Assert.Empty(codes.SavedPendingRegistrations);
            Assert.Empty(codes.SavedCodes);
        }

        [Fact]
        public void RequestVerificationCode_WithoutConfiguredDispatcher_ReturnsUnexpectedErrorWithoutWriting()
        {
            PlayerAccountRegistrationService service = new PlayerAccountRegistrationService(
                _repository, new PasswordHasher(), null);

            OperationResult result = service.RequestVerificationCode(CreateValidRequest(), CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.Common.Unexpected);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ResendVerificationCode_WithMissingEmail_RejectsWithEmailFormat(string email)
        {
            PlayerAccountRegistrationService service = CreateService();

            OperationResult result = service.ResendVerificationCode(email, CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.EmailFormat);
        }

        [Fact]
        public void ResendVerificationCode_WithoutConfiguredDispatcher_ReturnsUnexpectedError()
        {
            PlayerAccountRegistrationService service = new PlayerAccountRegistrationService(
                _repository, new PasswordHasher(), null);

            OperationResult result = service.ResendVerificationCode(SyntheticEmail, CultureCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.Common.Unexpected);
        }

        [Fact]
        public void CompleteRegistration_WithNullRequest_RejectsWithIncompleteFields()
        {
            PlayerAccountRegistrationService service = CreateService();

            OperationResult result = service.CompleteRegistration(null, "123456");

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.IncompleteFields);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void CompleteRegistration_WithMissingCode_RejectsWithIncorrectCode(string verificationCode)
        {
            PlayerAccountRegistrationService service = CreateService();

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), verificationCode);

            AssertRejectedWithoutWrites(result, ErrorKeys.Verification.IncorrectCode);
        }

        [Fact]
        public void CompleteRegistration_WithoutConfiguredDispatcher_ReturnsUnexpectedErrorWithoutWriting()
        {
            PlayerAccountRegistrationService service = new PlayerAccountRegistrationService(
                _repository, new PasswordHasher(), null);

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            AssertRejectedWithoutWrites(result, ErrorKeys.Common.Unexpected);
        }

        [Theory]
        [InlineData(VerificationCodeStatus.Invalid, ErrorKeys.Verification.IncorrectCode)]
        [InlineData(VerificationCodeStatus.Expired, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(VerificationCodeStatus.NoActiveCode, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(VerificationCodeStatus.TooManyAttempts, ErrorKeys.Verification.AttemptsExhausted)]
        [InlineData((VerificationCodeStatus)999, ErrorKeys.CreateAccount.DataModel)]
        public void CompleteRegistration_WithRejectedCode_DoesNotCreateAccount(
            VerificationCodeStatus status, string key)
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            codes.ValidationResultToReturn = new VerificationCodeValidationResult { Status = status };
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            AssertRejectedWithoutWrites(result, key);
            Assert.Empty(codes.DeletedPendingIds);
        }

        [Fact]
        public void CompleteRegistration_WithNullValidation_RejectsWithoutCreation()
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            codes.ValidationResultToReturn = null;
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            AssertRejectedWithoutWrites(result, ErrorKeys.CreateAccount.DataModel);
        }

        [Fact]
        public void CompleteRegistration_WithValidCode_CreatesAccountAndReturnsEmptyKey()
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Single(_repository.CreatedPlayers);
            Assert.Single(codes.DeletedPendingIds);
        }

        [Fact]
        public void ResendVerificationCode_WhenSavingCodeFails_Rejects()
        {
            VerificationCodeRepositoryStub codes = CreatePendingCodes();
            codes.IsCodeSaveSuccessful = false;
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult result = service.ResendVerificationCode(SyntheticEmail, CultureCode);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.CreateAccount.DataModel, result.ErrorKey);
            Assert.Single(codes.SavedCodes);
        }

        [Theory]
        [InlineData(PlayerExistenceLookupStatus.DataFailure)]
        [InlineData((PlayerExistenceLookupStatus)999)]
        [InlineData(PlayerExistenceLookupStatus.Exists)]
        public void Registration_WhenPendingLookupFails_RejectsWithoutCreatingOrSending(
            PlayerExistenceLookupStatus status)
        {
            VerificationCodeRepositoryStub codes = new VerificationCodeRepositoryStub { PendingStatusToReturn =
                status };
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);

            OperationResult confirmation = service.CompleteRegistration(CreateValidRequest(), "123456");
            OperationResult resend = service.ResendVerificationCode(SyntheticEmail, CultureCode);

            AssertRejectedWithoutWrites(confirmation, ErrorKeys.CreateAccount.DataModel);
            AssertRejectedWithoutWrites(resend, ErrorKeys.CreateAccount.DataModel);
            Assert.Empty(codes.ValidatedCodes);
            Assert.Empty(codes.SavedCodes);
        }

        private OperationResult CompleteDuplicateRegistration(VerificationCodeRepositoryStub codes,
            PlayerExistenceLookupStatus emailStatus, PlayerExistenceLookupStatus nicknameStatus)
        {
            PlayerAccountRegistrationService service = CreateServiceWithCodes(codes);
            _repository.CreationStatus = PlayerCreationStatus.DuplicateAccount;
            _repository.EmailStatusAfterCreation = emailStatus;
            _repository.NicknameStatusAfterCreation = nicknameStatus;

            OperationResult result = service.CompleteRegistration(CreateValidRequest(), "123456");

            return result;
        }

        private void AssertUnresolvedDuplicate(OperationResult result, string expectedErrorKey,
            int expectedNicknameLookups)
        {
            const int EmailLookupsBeforeAndAfterCreation = 2;

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
            AssertSingleCreationAttempt();
            Assert.Equal(EmailLookupsBeforeAndAfterCreation, _repository.LookedUpEmails.Count);
            Assert.All(_repository.LookedUpEmails, lookedUpEmail => Assert.Equal(SyntheticEmail, lookedUpEmail));
            Assert.Equal(expectedNicknameLookups, _repository.LookedUpNicknames.Count);
            Assert.All(_repository.LookedUpNicknames, nickname => Assert.Equal(PlayerNickname, nickname));
        }

        private static VerificationCodeRepositoryStub CreatePendingCodes()
        {
            return new VerificationCodeRepositoryStub
            {
                PendingRegistrationToReturn = new PendingRegistrationRecord
                {
                    PendingId = 1, Email = SyntheticEmail, Nickname = PlayerNickname,
                    PasswordHash = "stored-hash", ExpiresAtUtc = DateTime.UtcNow.AddMinutes(PendingRegistrationMinutes)
                }
            };
        }

        private PlayerAccountRegistrationService CreateServiceWithCodes(VerificationCodeRepositoryStub codes)
        {
            return new PlayerAccountRegistrationService(_repository, new PasswordHasher(),
                new AccountVerificationDispatcher(new VerificationCodeStore(codes), null));
        }

        private PlayerAccountRegistrationService CreateService()
        {
            return CreateServiceWithCodes(new VerificationCodeRepositoryStub());
        }

        private static PlayerAccountRegistration CreateValidRequest()
        {
            return CreateRequest(PlayerNickname, SyntheticEmail, SyntheticPassword);
        }

        private static PlayerAccountRegistration CreateRequest(string nickname, string email, string password)
        {
            return new PlayerAccountRegistration
            {
                Nickname = nickname,
                Email = email,
                Password = password,
                HasAcceptedTerms = true
            };
        }

        private void AssertSingleCreationAttempt()
        {
            PlayerRepositoryStub.CreatedPlayerRecord createdPlayer = Assert.Single(_repository.CreatedPlayers);
            Assert.Equal(PlayerNickname, createdPlayer.Nickname);
            Assert.Equal(SyntheticEmail, createdPlayer.Email);
            Assert.Equal("stored-hash", createdPlayer.PasswordHash);
        }

        private void AssertRejectedWithoutWrites(OperationResult result, string expectedErrorKey)
        {
            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
            Assert.Empty(_repository.CreatedPlayers);
        }

        private void AssertRejectedBeforeAnyLookup(PlayerAccountRegistration request, string expectedErrorKey)
        {
            PlayerAccountRegistrationService service = CreateService();

            OperationResult result = service.RequestVerificationCode(request, CultureCode);

            AssertRejectedWithoutWrites(result, expectedErrorKey);
            Assert.Empty(_repository.LookedUpEmails);
            Assert.Empty(_repository.LookedUpNicknames);
        }
    }
}
