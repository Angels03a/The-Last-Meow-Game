using Xunit;

using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class FriendNicknameValidatorTests
    {
        private const int MinimumNicknameLength = 3;
        private const int MaximumNicknameLength = 12;

        [Theory]
        [InlineData("abc", "abc")]
        [InlineData("Gato_01", "Gato_01")]
        [InlineData("abcdefghijkl", "abcdefghijkl")]
        [InlineData("  abc  ", "abc")]
        [InlineData("\tabc\n", "abc")]
        [InlineData("  abcdefghijkl  ", "abcdefghijkl")]
        public void TryNormalizeNickname_WithValidNickname_ReturnsTrueAndTrimmedNickname(
            string nickname,
            string expectedNormalizedNickname)
        {
            bool isValid = FriendNicknameValidator.TryNormalizeNickname(nickname, out string normalizedNickname);

            Assert.True(isValid);
            Assert.Equal(expectedNormalizedNickname, normalizedNickname);
        }

        [Theory]
        [InlineData(MinimumNicknameLength)]
        [InlineData(MaximumNicknameLength)]
        public void TryNormalizeNickname_AtLengthLimits_ReturnsTrueAndSameNickname(int length)
        {
            string nickname = new string('a', length);

            bool isValid = FriendNicknameValidator.TryNormalizeNickname(nickname, out string normalizedNickname);

            Assert.True(isValid);
            Assert.Equal(nickname, normalizedNickname);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("     ")]
        [InlineData("\t")]
        [InlineData("ab")]
        [InlineData("  ab  ")]
        [InlineData("abcdefghijklm")]
        [InlineData("  abcdefghijklm  ")]
        [InlineData("a@b.com")]
        [InlineData("@abc")]
        [InlineData("abc@")]
        [InlineData("jugador@uv.mx")]
        [InlineData("  a@b  ")]
        public void TryNormalizeNickname_WithInvalidNickname_ReturnsFalseAndEmptyNickname(string nickname)
        {
            bool isValid = FriendNicknameValidator.TryNormalizeNickname(nickname, out string normalizedNickname);

            Assert.False(isValid);
            Assert.Equal(string.Empty, normalizedNickname);
        }
    }
}
