using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class PlayerProfileServiceTests
    {
        private const string ValidToken = "valid-token";
        private const int PlayerUserId = 7;
        private const string Nickname = "Whiskers";
        private const string AvatarKey = "AVATAR_LION";

        private readonly ProfileRepositoryDouble _repository = new ProfileRepositoryDouble();
        private readonly SessionIdentityDouble _identity = new SessionIdentityDouble();

        public PlayerProfileServiceTests()
        {
            _identity.TokenToUserId[ValidToken] = PlayerUserId;
        }

        [Fact]
        public void GetProfile_WithValidSession_ReturnsTheStoredProfileOfThatPlayer()
        {
            PlayerProfileService service = CreateService();
            DateTime passwordChangedAtUtc = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
            _repository.Lookup = new PlayerProfileLookup
            {
                Status = PlayerProfileLookupStatus.Found,
                Nickname = Nickname,
                Email = "whiskers@example.com",
                AvatarKey = AvatarKey,
                PersonalRank = 1,
                PasswordChangedAtUtc = passwordChangedAtUtc
            };

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(Nickname, result.Nickname);
            Assert.Equal("whiskers@example.com", result.Email);
            Assert.Equal(AvatarKey, result.AvatarKey);
            Assert.Equal(passwordChangedAtUtc, result.PasswordChangedAtUtc);
            Assert.Equal(new[] { PlayerUserId }, _repository.LookedUpUserIds);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("AVATAR_OLD")]
        public void GetProfile_WithMissingOrUnknownStoredAvatar_ReturnsTheDefaultAvatar(string storedAvatarKey)
        {
            PlayerProfileService service = CreateService();
            _repository.Lookup = CreateFoundLookup(storedAvatarKey);

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, result.AvatarKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown-token")]
        public void GetProfile_WithInvalidToken_RejectsWithInvalidSessionWithoutReadingTheProfile(string token)
        {
            PlayerProfileService service = CreateService();

            PlayerProfile result = service.GetProfile(token);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Empty(_repository.LookedUpUserIds);
        }

        [Fact]
        public void GetProfile_WhenTheProfileDoesNotExist_RejectsWithInvalidSessionAndNoData()
        {
            PlayerProfileService service = CreateService();
            _repository.Lookup = new PlayerProfileLookup { Status = PlayerProfileLookupStatus.NotFound };

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(result.Nickname);
            Assert.Null(result.Email);
            Assert.Null(result.AvatarKey);
        }

        [Fact]
        public void GetProfile_WhenTheQueryFails_RejectsWithDataModelErrorAndDoesNotLeakTheLookupData()
        {
            PlayerProfileService service = CreateService();
            _repository.Lookup = CreateFoundLookup(AvatarKey);
            _repository.Lookup.Status = PlayerProfileLookupStatus.DataFailure;

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.DataModel, result.ErrorKey);
            Assert.Null(result.Nickname);
            Assert.Null(result.Email);
            Assert.Null(result.AvatarKey);
        }

        [Fact]
        public void GetProfile_WhenTheLookupStatusIsNotRecognized_RejectsWithUnexpectedError()
        {
            PlayerProfileService service = CreateService();
            _repository.Lookup = CreateFoundLookup(AvatarKey);
            _repository.Lookup.Status = (PlayerProfileLookupStatus)99;

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, result.ErrorKey);
            Assert.Null(result.Nickname);
        }

        [Fact]
        public void GetProfile_WhenLookupIsNull_RejectsWithoutProfileData()
        {
            PlayerProfileService service = CreateService();
            _repository.Lookup = null;

            PlayerProfile result = service.GetProfile(ValidToken);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.DataModel, result.ErrorKey);
            Assert.Null(result.Nickname);
            Assert.Null(result.Email);
            Assert.Null(result.AvatarKey);
        }

        [Fact]
        public void UpdateProfile_WithValidRequest_SavesTheProfileAndSynchronizesTheSessionNickname()
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            ProfileRepositoryDouble.NicknameCheck check = Assert.Single(_repository.NicknameChecks);
            Assert.Equal(PlayerUserId, check.UserId);
            Assert.Equal(Nickname, check.Nickname);
            ProfileRepositoryDouble.UpdateCall update = Assert.Single(_repository.Updates);
            Assert.Equal(PlayerUserId, update.UserId);
            Assert.Equal(Nickname, update.Update.Nickname);
            Assert.Equal(AvatarKey, update.Update.AvatarKey);
            SessionIdentityDouble.ProfileSync sync = Assert.Single(_identity.ProfileSyncs);
            Assert.Equal(ValidToken, sync.SessionToken);
            Assert.Equal(Nickname, sync.Nickname);
            Assert.Equal(AvatarKey, sync.AvatarKey);
        }

        [Fact]
        public void UpdateProfile_WithNullRequest_RejectsWithUnexpectedErrorWithoutTouchingTheRepository()
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(null);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("ab")]
        [InlineData("thirteenchars")]
        [InlineData("bad name")]
        public void UpdateProfile_WithInvalidNickname_RejectsWithNicknameFormatWithoutTouchingTheRepository(
            string nickname)
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.NicknameFormat, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("AVATAR_UNKNOWN")]
        public void UpdateProfile_WithAvatarOutsideTheCatalog_RejectsWithAvatarErrorWithoutTouchingTheRepository(
            string avatarKey)
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, avatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.AvatarNotValid, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Fact]
        public void UpdateProfile_WithInvalidNicknameAndInvalidAvatar_ReportsTheNicknameErrorFirst()
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, "ab", "AVATAR_UNKNOWN"));

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.NicknameFormat, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown-token")]
        public void UpdateProfile_WithInvalidToken_RejectsWithInvalidSessionWithoutTouchingTheRepository(string token)
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest(token, Nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Fact]
        public void UpdateProfile_WithInvalidTokenAndInvalidNickname_ReportsTheNicknameErrorFirst()
        {
            PlayerProfileService service = CreateService();

            OperationResult result = service.UpdateProfile(CreateRequest("unknown-token", "ab", AvatarKey));

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.NicknameFormat, result.ErrorKey);
            AssertNothingWrittenOrChecked();
        }

        [Fact]
        public void UpdateProfile_WhenAnotherPlayerUsesTheNickname_RejectsWithNicknameTakenWithoutSaving()
        {
            PlayerProfileService service = CreateService();
            _repository.NicknameStatus = PlayerExistenceLookupStatus.Exists;

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.NicknameTaken, result.ErrorKey);
            Assert.Single(_repository.NicknameChecks);
            Assert.Empty(_repository.Updates);
            Assert.Empty(_identity.ProfileSyncs);
        }

        [Fact]
        public void UpdateProfile_WhenTheNicknameCheckFails_RejectsWithDataModelErrorWithoutSaving()
        {
            PlayerProfileService service = CreateService();
            _repository.NicknameStatus = PlayerExistenceLookupStatus.DataFailure;

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Profile.DataModel, result.ErrorKey);
            Assert.Empty(_repository.Updates);
            Assert.Empty(_identity.ProfileSyncs);
        }

        [Fact]
        public void UpdateProfile_WhenNicknameStatusIsUnknown_RejectsWithoutSaving()
        {
            PlayerProfileService service = CreateService();
            _repository.NicknameStatus = (PlayerExistenceLookupStatus)99;

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, result.ErrorKey);
            Assert.Empty(_repository.Updates);
            Assert.Empty(_identity.ProfileSyncs);
        }

        [Theory]
        [InlineData(PlayerProfileUpdateStatus.NicknameTaken, ErrorKeys.Profile.NicknameTaken)]
        [InlineData(PlayerProfileUpdateStatus.PlayerNotFound, ErrorKeys.Common.InvalidSession)]
        [InlineData(PlayerProfileUpdateStatus.DataFailure, ErrorKeys.Profile.DataModel)]
        [InlineData((PlayerProfileUpdateStatus)99, ErrorKeys.Common.Unexpected)]
        public void UpdateProfile_WhenTheSaveIsRejected_ReturnsTheMatchingErrorWithoutChangingTheSession(
            PlayerProfileUpdateStatus updateStatus,
            string expectedErrorKey)
        {
            PlayerProfileService service = CreateService();
            _repository.UpdateStatus = updateStatus;

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.False(result.IsSuccess);
            Assert.Equal(expectedErrorKey, result.ErrorKey);
            Assert.Single(_repository.Updates);
            Assert.Empty(_identity.ProfileSyncs);
        }

        [Fact]
        public void UpdateProfile_WhenTheSessionProfileCannotBeSynchronized_StillReportsSuccessBecauseItWasSaved()
        {
            PlayerProfileService service = CreateService();
            _identity.IsSyncSuccessful = false;

            OperationResult result = service.UpdateProfile(CreateRequest(ValidToken, Nickname, AvatarKey));

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Single(_repository.Updates);
            Assert.Single(_identity.ProfileSyncs);
        }

        private PlayerProfileService CreateService()
        {
            return new PlayerProfileService(_repository, _identity, new IdentityAuthorizer(_identity));
        }

        private static PlayerProfileLookup CreateFoundLookup(string avatarKey)
        {
            return new PlayerProfileLookup
            {
                Status = PlayerProfileLookupStatus.Found,
                Nickname = Nickname,
                Email = "whiskers@example.com",
                AvatarKey = avatarKey,
                PersonalRank = 1
            };
        }

        private static PlayerProfileChanges CreateRequest(
            string token,
            string nickname,
            string avatarKey)
        {
            return new PlayerProfileChanges
            {
                SessionToken = token,
                Nickname = nickname,
                AvatarKey = avatarKey
            };
        }

        private void AssertNothingWrittenOrChecked()
        {
            Assert.Empty(_repository.NicknameChecks);
            Assert.Empty(_repository.Updates);
            Assert.Empty(_identity.ProfileSyncs);
        }

        private sealed class ProfileRepositoryDouble : IPlayerProfileRepository
        {
            internal PlayerProfileLookup Lookup { get; set; }

            internal PlayerExistenceLookupStatus NicknameStatus { get; set; } = PlayerExistenceLookupStatus.NotFound;

            internal PlayerProfileUpdateStatus UpdateStatus { get; set; } = PlayerProfileUpdateStatus.Updated;

            internal List<int> LookedUpUserIds { get; } = new List<int>();

            internal List<NicknameCheck> NicknameChecks { get; } = new List<NicknameCheck>();

            internal List<UpdateCall> Updates { get; } = new List<UpdateCall>();

            public PlayerProfileLookup FindProfileByUserId(int userId)
            {
                LookedUpUserIds.Add(userId);

                return Lookup;
            }

            public PlayerExistenceLookupStatus FindNicknameExistenceStatusForOtherUsers(int userId, string nickname)
            {
                NicknameChecks.Add(new NicknameCheck(userId, nickname));

                return NicknameStatus;
            }

            public PlayerProfileUpdateStatus UpdateProfile(int userId, PlayerProfileUpdate profileUpdate)
            {
                Updates.Add(new UpdateCall(userId, profileUpdate));

                return UpdateStatus;
            }

            internal sealed class NicknameCheck
            {
                internal NicknameCheck(int userId, string nickname)
                {
                    UserId = userId;
                    Nickname = nickname;
                }

                internal int UserId { get; }

                internal string Nickname { get; }
            }

            internal sealed class UpdateCall
            {
                internal UpdateCall(int userId, PlayerProfileUpdate update)
                {
                    UserId = userId;
                    Update = update;
                }

                internal int UserId { get; }

                internal PlayerProfileUpdate Update { get; }
            }
        }

        private sealed class SessionIdentityDouble : ISessionIdentityProvider
        {
            internal Dictionary<string, int> TokenToUserId { get; } = new Dictionary<string, int>();

            internal bool IsSyncSuccessful { get; set; } = true;

            internal List<ProfileSync> ProfileSyncs { get; } = new List<ProfileSync>();

            public bool TryGetUserId(string sessionToken, out int userId)
            {
                userId = 0;

                return sessionToken != null && TokenToUserId.TryGetValue(sessionToken, out userId);
            }

            public bool TryUpdateProfile(string sessionToken, string nickname, string avatarKey)
            {
                ProfileSyncs.Add(new ProfileSync(sessionToken, nickname, avatarKey));

                return IsSyncSuccessful;
            }

            internal sealed class ProfileSync
            {
                internal ProfileSync(string sessionToken, string nickname, string avatarKey)
                {
                    SessionToken = sessionToken;
                    Nickname = nickname;
                    AvatarKey = avatarKey;
                }

                internal string SessionToken { get; }

                internal string Nickname { get; }

                internal string AvatarKey { get; }
            }
        }
    }
}