using System.Text;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Validators
{
    public static class ChatValidator
    {
        private const char TrimmedSpace = ' ';

        public static bool TryValidateText(string text, out string normalizedText, out string errorKey)
        {
            normalizedText = null;
            errorKey = ErrorKeys.Lobby.ChatEmpty;
            bool isValid = false;

            if (text != null)
            {
                string trimmedText = text.Trim(TrimmedSpace);

                if (trimmedText.Length > ValidationRules.EmptyTextLength)
                {
                    if (trimmedText.Length > ValidationRules.ChatMaximumMessageLengthCharacters)
                    {
                        errorKey = ErrorKeys.Lobby.ChatTooLong;
                    }
                    else if (!HasAllowedCharacters(trimmedText))
                    {
                        errorKey = ErrorKeys.Lobby.ChatCharacters;
                    }
                    else
                    {
                        normalizedText = trimmedText.Normalize(NormalizationForm.FormC);
                        errorKey = string.Empty;
                        isValid = true;
                    }
                }
            }

            return isValid;
        }

        private static bool HasAllowedCharacters(string text)
        {
            int currentIndex = ValidationRules.EmptyTextLength;
            bool hasAllowedCharacters = true;

            while (currentIndex < text.Length && hasAllowedCharacters)
            {
                char character = text[currentIndex];
                hasAllowedCharacters = ValidationRules.ChatAllowedCharacters.IndexOf(character)
                    != ValidationRules.InvalidCharacterIndex;
                currentIndex++;
            }

            return hasAllowedCharacters;
        }
    }
}