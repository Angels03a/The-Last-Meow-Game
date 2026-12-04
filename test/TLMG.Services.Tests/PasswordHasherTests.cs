using System;

using Xunit;

using TLMG.Services.Accounts;

namespace TLMG.Services.Tests
{
    public class PasswordHasherTests
    {
        private const string SyntheticPassword = "Synthetic12!";

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void HashPassword_WithMissingPassword_ReturnsNull(string password)
        {
            PasswordHasher hasher = new PasswordHasher();

            string hash = hasher.HashPassword(password);

            Assert.Null(hash);
        }

        [Theory]
        [InlineData(SyntheticPassword)]
        [InlineData("a")]
        [InlineData(" ")]
        [InlineData("ñ猫")]
        [InlineData("longer synthetic password 123!")]
        public void VerifyPassword_WithOwnHash_ReturnsTrue(string password)
        {
            PasswordHasher hasher = new PasswordHasher();
            string hash = hasher.HashPassword(password);

            bool wasVerified = hasher.VerifyPassword(password, hash);

            Assert.True(wasVerified);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("v0$a$b")]
        [InlineData("v1$!$!")]
        [InlineData("v1$AA==$AA==")]
        [InlineData("v1$$")]
        [InlineData("v1$a")]
        [InlineData("v1$a$b$c")]
        public void VerifyPassword_WithMalformedHash_ReturnsFalse(string hash)
        {
            PasswordHasher hasher = new PasswordHasher();

            bool wasVerified = hasher.VerifyPassword("synthetic", hash);

            Assert.False(wasVerified);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("wrong")]
        [InlineData("synthetic12!")]
        public void VerifyPassword_WithWrongPassword_ReturnsFalse(string password)
        {
            PasswordHasher hasher = new PasswordHasher();
            string hash = hasher.HashPassword(SyntheticPassword);

            bool wasVerified = hasher.VerifyPassword(password, hash);

            Assert.False(wasVerified);
        }

        [Fact]
        public void HashPassword_WithSameInput_UsesDifferentSalts()
        {
            PasswordHasher hasher = new PasswordHasher();
            string firstHash = hasher.HashPassword(SyntheticPassword);

            string secondHash = hasher.HashPassword(SyntheticPassword);

            Assert.NotEqual(firstHash, secondHash);
        }

    }
}
