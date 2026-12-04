using System;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class PlayerLogInServiceTests
    {
        private const string SyntheticPassword = "Synthetic12!";
        private const string SyntheticEmail = "player@example.test";
        private const string PlayerNickname = "Player";
        private const string IncorrectPassword = "Wrong12!";
        private const string InactiveUserState = "USER_INACTIVE";
        private const int PlayerUserId = 7;

        private readonly PasswordHasher _hasher = new PasswordHasher();
        private readonly PlayerRepositoryStub _repository = new PlayerRepositoryStub();
        private readonly SessionRegistry _registry = new SessionRegistry();
        private LoginReportRepository _reports;

        [Theory]
        [InlineData("AVATAR_LION", "AVATAR_LION")]
        [InlineData(null, AvatarCatalog.DefaultAvatarKey)]
        [InlineData("AVATAR_UNKNOWN", AvatarCatalog.DefaultAvatarKey)]
        public void LogIn_WithValidAccount_CreatesSessionForThatPlayerAndRecordsTheLogIn(
            string storedAvatarKey, string expectedAvatarKey)
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.AvatarKey = storedAvatarKey;

            ResultWithNotification<SessionAuthentication> result = service.LogIn(CreateRequest(SyntheticPassword));

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, result.OperationResult.ErrorKey);
            Assert.Equal(PlayerUserId, result.OperationResult.UserId);
            Assert.Equal(PlayerNickname, result.OperationResult.Nickname);
            Assert.True(_registry.TryFindSessionByToken(
                result.OperationResult.SessionToken, out PlayerSession session));
            Assert.Equal(PlayerUserId, session.UserId);
            Assert.Equal(PlayerNickname, session.Nickname);
            Assert.Equal(expectedAvatarKey, session.AvatarKey);
            Assert.Equal(new[] { PlayerUserId }, _repository.UpdatedLogInUserIds);
            Assert.Empty(result.Notifications);
        }

        [Fact]
        public void LogIn_WithEmailInOtherCaseAndSpaces_LooksUpTheNormalizedEmail()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            LogInCredentials request = new LogInCredentials
            {
                Email = "  PLAYER@Example.TEST  ",
                Password = SyntheticPassword
            };

            SessionAuthentication result = service.LogIn(request).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Equal(new[] { SyntheticEmail }, _repository.LookedUpEmails);
        }

        [Theory]
        [InlineData(null, "p", ErrorKeys.Login.IncompleteFields)]
        [InlineData("", "p", ErrorKeys.Login.IncompleteFields)]
        [InlineData("  ", "p", ErrorKeys.Login.IncompleteFields)]
        [InlineData(SyntheticEmail, null, ErrorKeys.Login.IncompleteFields)]
        [InlineData(SyntheticEmail, "", ErrorKeys.Login.IncompleteFields)]
        [InlineData(SyntheticEmail, " ", ErrorKeys.Login.IncompleteFields)]
        [InlineData("bad", "p", ErrorKeys.Login.EmailFormat)]
        [InlineData("abcde@example.test", "p", ErrorKeys.Login.EmailFormat)]
        public void LogIn_WithInvalidFields_RejectsBeforeAnyLookup(
            string email,
            string password,
            string expectedErrorKey)
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            LogInCredentials request = new LogInCredentials { Email = email, Password = password };

            SessionAuthentication result = service.LogIn(request).OperationResult;

            AssertRejectedWithoutSideEffects(result, expectedErrorKey);
            Assert.Empty(_repository.LookedUpEmails);
        }

        [Fact]
        public void LogIn_WithNullRequest_RejectsWithIncompleteFields()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();

            SessionAuthentication result = service.LogIn(null).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.IncompleteFields);
            Assert.Empty(_repository.LookedUpEmails);
        }

        [Fact]
        public void LogIn_WithUnknownEmail_RejectsWithInvalidCredentials()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.Status = CredentialsLookupStatus.NotFound;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.InvalidCredentials);
        }

        [Fact]
        public void LogIn_WithWrongPassword_RejectsWithSameErrorAsUnknownEmail()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();

            SessionAuthentication result = service.LogIn(CreateRequest(IncorrectPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.InvalidCredentials);
        }

        [Theory]
        [InlineData(InactiveUserState)]
        [InlineData("")]
        [InlineData(null)]
        public void LogIn_WithCorrectPasswordButAccountNotActive_RejectsWithInvalidCredentials(string accountState)
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.State = accountState;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.InvalidCredentials);
        }

        [Theory]
        [InlineData(ValidationRules.SuspendedUserState, SuspensionLiftStatus.StillSuspended,
            "Login_AccountSuspendedError")]
        [InlineData(ValidationRules.BannedUserState, SuspensionLiftStatus.NotSuspended, "Login_AccountBannedError")]
        [InlineData(ValidationRules.SuspendedUserState, SuspensionLiftStatus.DataFailure, ErrorKeys.Login.DataModel)]
        public void LogIn_WithSanctionOrPersistenceFailure_RejectsWithoutSession(
            string accountState, SuspensionLiftStatus status, string expectedErrorKey)
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.State = accountState;
            _reports.StatusOverride = status;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, expectedErrorKey);
        }

        [Fact]
        public void LogIn_WithExpiredSuspension_GrantsSessionAfterLift()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.State = ValidationRules.SuspendedUserState;
            _reports.StatusOverride = SuspensionLiftStatus.Lifted;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.True(_registry.TryFindSessionByToken(result.SessionToken, out PlayerSession session));
            Assert.Equal(PlayerUserId, session.UserId);
            Assert.Equal(new[] { PlayerUserId }, _repository.UpdatedLogInUserIds);
        }

        [Fact]
        public void LogIn_WhenCredentialsLookupFails_RejectsWithDataModelError()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials.Status = CredentialsLookupStatus.DataFailure;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.DataModel);
        }

        [Fact]
        public void LogIn_WhenLookupIsNull_RejectsWithoutSession()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.Credentials = null;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.DataModel);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void LogIn_WhenLookupIsIncompleteOrUnknown_RejectsWithoutSession(int scenario)
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            if (scenario == 0)
            {
                _repository.Credentials.PasswordHash = null;
            }
            if (scenario == 1)
            {
                _repository.Credentials.Nickname = null;
            }
            if (scenario == 2)
            {
                _repository.Credentials.UserId = 0;
            }
            if (scenario == 3)
            {
                _repository.Credentials.Status = (CredentialsLookupStatus)999;
            }

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Login.DataModel);
        }

        [Fact]
        public void LogIn_WhenLastLogInUpdateFails_RejectsWithDataModelErrorAndNoSession()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.IsUpdateSuccessful = false;

            SessionAuthentication result = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Login.DataModel, result.ErrorKey);
            Assert.Null(result.SessionToken);
            Assert.Null(result.Nickname);
        }

        [Fact]
        public void LogIn_WhenTheRepositoryThrows_PropagatesTheExceptionWithoutSession()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            _repository.IsLookupExceptionEnabled = true;

            void LogIn()
            {
                service.LogIn(CreateRequest(SyntheticPassword));
            }

            Assert.Throws<InvalidOperationException>(LogIn);
            Assert.Empty(_repository.UpdatedLogInUserIds);
        }

        [Fact]
        public void LogIn_ForPlayerWithOpenSession_InvalidatesTheOldTokenAndIssuesANewOne()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            string oldToken = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult.SessionToken;

            SessionAuthentication second = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult;

            Assert.True(second.IsSuccess);
            Assert.NotEqual(oldToken, second.SessionToken);
            Assert.False(_registry.TryFindSessionByToken(oldToken, out _));
            Assert.True(_registry.TryFindSessionByToken(second.SessionToken, out _));
        }

        [Fact]
        public void LogIn_WithWrongPasswordForPlayerWithOpenSession_KeepsTheOpenSession()
        {
            PlayerLogInService service = CreateServiceWithActiveAccount();
            string openToken = service.LogIn(CreateRequest(SyntheticPassword)).OperationResult.SessionToken;

            SessionAuthentication rejected = service.LogIn(CreateRequest(IncorrectPassword)).OperationResult;

            Assert.False(rejected.IsSuccess);
            Assert.True(_registry.TryFindSessionByToken(openToken, out _));
            Assert.Equal(new[] { PlayerUserId }, _repository.UpdatedLogInUserIds);
        }

        [Fact]
        public void LogIn_WithRejectedSessionReplacement_ReturnsUnexpectedWithoutTokenOrNotifications()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(ValidationRules.MinimumPlayersPerMatchCount);
            scenario.SubscribeAll();
            PlayerLogInService service = CreateServiceWithActiveAccount(scenario.Registry);
            _repository.Credentials.UserId = scenario.CreatorUserId;
            scenario.Clock.SetKind(DateTimeKind.Unspecified);

            ResultWithNotification<SessionAuthentication> result = service.LogIn(CreateRequest(SyntheticPassword));

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, result.OperationResult.ErrorKey);
            Assert.Null(result.OperationResult.SessionToken);
            Assert.Empty(result.Notifications);
            Assert.True(scenario.Registry.TryFindSessionByToken(scenario.TokenOf(scenario.CreatorUserId), out _));
        }

        private PlayerLogInService CreateServiceWithActiveAccount(SessionRegistry registry = null)
        {
            _repository.Credentials = new PlayerCredentials
            {
                Status = CredentialsLookupStatus.Found,
                UserId = PlayerUserId,
                Nickname = PlayerNickname,
                State = ValidationRules.ActiveUserState,
                PasswordHash = _hasher.HashPassword(SyntheticPassword)
            };

            registry = registry ?? _registry;
            _reports = new LoginReportRepository(_repository);
            ReportService reports = new ReportService(
                _reports,
                registry,
                MatchHistoryStub.CreateCoordinator(registry));
            return new PlayerLogInService(_repository, _hasher, registry, reports);
        }

        private static LogInCredentials CreateRequest(string password)
        {
            return new LogInCredentials { Email = SyntheticEmail, Password = password };
        }

        private void AssertRejectedWithoutSideEffects(SessionAuthentication result, string expectedErrorKey)
        {
            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
            Assert.Null(result.SessionToken);
            Assert.Null(result.Nickname);
            Assert.Equal(ValidationRules.NoUserId, result.UserId);
            Assert.False(result.IsGuest);
            Assert.Empty(_repository.UpdatedLogInUserIds);
        }
    }
}