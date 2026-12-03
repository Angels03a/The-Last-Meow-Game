using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Validators;

namespace TLMG.Domain.Tests
{
    public class ChatValidatorTests
    {
        private const int MaximumMessageLength = 160;
        private const string AllowedLetterText = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

        [Theory]
        [InlineData("a", "a")]
        [InlineData("Z", "Z")]
        [InlineData("0", "0")]
        [InlineData("Á", "Á")]
        [InlineData("É", "É")]
        [InlineData("Í", "Í")]
        [InlineData("Ó", "Ó")]
        [InlineData("Ú", "Ú")]
        [InlineData("á", "á")]
        [InlineData("é", "é")]
        [InlineData("í", "í")]
        [InlineData("ó", "ó")]
        [InlineData("ú", "ú")]
        [InlineData("Ñ", "Ñ")]
        [InlineData("ñ", "ñ")]
        [InlineData(",", ",")]
        [InlineData("?", "?")]
        [InlineData("¿", "¿")]
        [InlineData(AllowedLetterText, AllowedLetterText)]
        [InlineData("0123456789", "0123456789")]
        [InlineData("hola mundo", "hola mundo")]
        [InlineData("hola   mundo", "hola   mundo")]
        [InlineData("  hola  ", "hola")]
        [InlineData("¿Qué, tal?", "¿Qué, tal?")]
        public void TryValidateText_WithAllowedText_ReturnsSuccessAndNormalizedText(
            string text, string expectedNormalizedText)
        {
            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
            Assert.Equal(expectedNormalizedText, normalizedText);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("   ")]
        public void TryValidateText_WithMissingOrOnlySpaces_ReturnsChatEmptyError(string text)
        {
            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.ChatEmpty, errorKey);
            Assert.Null(normalizedText);
        }

        [Theory]
        [InlineData("ü")]
        [InlineData("Ü")]
        [InlineData("ç")]
        [InlineData("!")]
        [InlineData("¡")]
        [InlineData(".")]
        [InlineData("-")]
        [InlineData("_")]
        [InlineData("@")]
        [InlineData("\t")]
        [InlineData("\n")]
        [InlineData("\r")]
        [InlineData("😀")]
        [InlineData("á́")]
        [InlineData("\tabc")]
        [InlineData("abc\n")]
        [InlineData("hola\nmundo")]
        [InlineData("hola!")]
        [InlineData("¡hola")]
        public void TryValidateText_WithCharacterOutsideTheList_ReturnsChatCharactersError(string text)
        {
            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.ChatCharacters, errorKey);
            Assert.Null(normalizedText);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(MaximumMessageLength - 1)]
        [InlineData(MaximumMessageLength)]
        public void TryValidateText_UpToMaximumLength_ReturnsSuccessAndSameText(int length)
        {
            string text = new string('a', length);

            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
            Assert.Equal(text, normalizedText);
        }

        [Theory]
        [InlineData(MaximumMessageLength + 1)]
        [InlineData(MaximumMessageLength * 10)]
        public void TryValidateText_AboveMaximumLength_ReturnsChatTooLongError(int length)
        {
            string text = new string('a', length);

            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.ChatTooLong, errorKey);
            Assert.Null(normalizedText);
        }

        [Fact]
        public void TryValidateText_WithMaximumLengthAndSurroundingSpaces_ReturnsSuccessAndTrimmedText()
        {
            string trimmedText = new string('a', MaximumMessageLength);
            string text = "   " + trimmedText + "   ";

            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.True(isValid);
            Assert.Equal(string.Empty, errorKey);
            Assert.Equal(trimmedText, normalizedText);
        }

        [Fact]
        public void TryValidateText_AboveMaximumLengthWithSurroundingSpaces_ReturnsChatTooLongError()
        {
            string text = "   " + new string('a', MaximumMessageLength + 1) + "   ";

            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.ChatTooLong, errorKey);
            Assert.Null(normalizedText);
        }

        [Fact]
        public void TryValidateText_TooLongWithCharacterOutsideTheList_ReturnsChatTooLongError()
        {
            string text = new string('a', MaximumMessageLength) + "!";

            bool isValid = ChatValidator.TryValidateText(text, out string normalizedText, out string errorKey);

            Assert.False(isValid);
            Assert.Equal(ErrorKeys.Lobby.ChatTooLong, errorKey);
            Assert.Null(normalizedText);
        }
    }
}