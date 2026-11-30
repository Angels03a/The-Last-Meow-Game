using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class PlayerProfileValidatorTests
    {
        private const string ValidNickname = "Player";
        private const string ValidAvatarKey = AvatarCatalog.DefaultAvatarKey;

        [Theory]
        [InlineData("abc", "AVATAR_CAT")]
        [InlineData("abcdefghijkl", "AVATAR_ALIEN")]
        [InlineData("Cat_1", "AVATAR_ZOMBIE")]
        public void TryValidateProfileUpdate_WithValidNicknameAndAvatar_ReturnsSuccess(
            string nickname, string avatarKey)
        {
            PlayerProfileUpdate update = new PlayerProfileUpdate { Nickname = nickname, AvatarKey = avatarKey };

            bool isValid = PlayerProfileValidator.TryValidateProfileUpdate(update, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
        }

        [Fact]
        public void TryValidateProfileUpdate_WithNullUpdate_ReturnsAnError()
        {
            PlayerProfileUpdate update = null;

            bool isValid = PlayerProfileValidator.TryValidateProfileUpdate(update, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Common.Unexpected, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("ab")]
        [InlineData("abcdefghijklm")]
        [InlineData("Cat One")]
        [InlineData("Gatñ")]
        public void TryValidateProfileUpdate_WithInvalidNickname_ReturnsProfileNicknameFormatError(string nickname)
        {
            PlayerProfileUpdate update = new PlayerProfileUpdate { Nickname = nickname, AvatarKey = ValidAvatarKey };

            bool isValid = PlayerProfileValidator.TryValidateProfileUpdate(update, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Profile.NicknameFormat, errorKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("AVATAR_UNKNOWN")]
        [InlineData("AVATAR_CAT ")]
        public void TryValidateProfileUpdate_WithInvalidAvatar_ReturnsAvatarNotValidError(string avatarKey)
        {
            PlayerProfileUpdate update = new PlayerProfileUpdate { Nickname = ValidNickname, AvatarKey = avatarKey };

            bool isValid = PlayerProfileValidator.TryValidateProfileUpdate(update, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Profile.AvatarNotValid, errorKey);
        }

        [Fact]
        public void TryValidateProfileUpdate_WithInvalidNicknameAndAvatar_ReportsTheNicknameFirst()
        {
            PlayerProfileUpdate update = new PlayerProfileUpdate { Nickname = "ab", AvatarKey = "AVATAR_UNKNOWN" };

            bool isValid = PlayerProfileValidator.TryValidateProfileUpdate(update, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Profile.NicknameFormat, errorKey);
        }
    }
}