using Xunit;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Tests
{
    public class AvatarCatalogTests
    {
        [Theory]
        [InlineData("AVATAR_CAT")]
        [InlineData("AVATAR_ZOMBIE")]
        [InlineData("AVATAR_SKULL")]
        [InlineData("AVATAR_ROCKET")]
        [InlineData("AVATAR_TIGER")]
        [InlineData("AVATAR_LION")]
        [InlineData("AVATAR_FROG")]
        [InlineData("AVATAR_ALIEN")]
        public void IsValidKey_WithCatalogKey_ReturnsTrueAndNormalizeKeepsIt(string avatarKey)
        {
            bool isValid = AvatarCatalog.IsValidKey(avatarKey);
            string normalizedKey = AvatarCatalog.NormalizeKey(avatarKey);

            Assert.True(isValid);
            Assert.Equal(avatarKey, normalizedKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("AVATAR_UNKNOWN")]
        [InlineData("AVATAR_CAT ")]
        [InlineData("AVATAR")]
        public void IsValidKey_WithKeyOutsideTheCatalog_ReturnsFalseAndNormalizeUsesTheDefault(string avatarKey)
        {
            bool isValid = AvatarCatalog.IsValidKey(avatarKey);
            string normalizedKey = AvatarCatalog.NormalizeKey(avatarKey);

            Assert.False(isValid);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, normalizedKey);
        }

        [Fact]
        public void DefaultAvatarKey_Always_IsTheCatAvatarAndIsValid()
        {
            string defaultKey = AvatarCatalog.DefaultAvatarKey;

            Assert.Equal("AVATAR_CAT", defaultKey);
            Assert.True(AvatarCatalog.IsValidKey(defaultKey));
        }
    }
}
