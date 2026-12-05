using TLMG.Client.Models;
using Xunit;

namespace TLMG.Client.Tests
{
    public class AvatarCatalogTests
    {
        [Theory]
        [InlineData(AvatarCatalog.DefaultAvatarKey, "🐱")]
        [InlineData(AvatarCatalog.ZombieAvatarKey, "🧟")]
        [InlineData(AvatarCatalog.SkullAvatarKey, "💀")]
        [InlineData(AvatarCatalog.RocketAvatarKey, "🚀")]
        [InlineData(AvatarCatalog.TigerAvatarKey, "🐯")]
        [InlineData(AvatarCatalog.LionAvatarKey, "🦁")]
        [InlineData(AvatarCatalog.FrogAvatarKey, "🐸")]
        [InlineData(AvatarCatalog.AlienAvatarKey, "👾")]
        [InlineData(null, "🐱")]
        [InlineData("", "🐱")]
        [InlineData("unknown", "🐱")]
        [InlineData("avatar_cat", "🐱")]
        public void FindEmoji_WithKey_ReturnsExpectedEmoji(string key, string expected)
        {
            Assert.Equal(expected, AvatarCatalog.FindEmoji(key));
        }
    }
}
