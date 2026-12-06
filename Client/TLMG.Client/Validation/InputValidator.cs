using TLMG.Client.Constants;

namespace TLMG.Client.Validation
{
    public static class InputValidator
    {
        private const int MinimumCharacterIndex = 0;
        private const int EmptyLength = 0;
        private const int InitialStrengthScore = 0;
        private const int DomainIndexOffset = 1;
        private const char AtSymbol = '@';

        private const string NicknameFormatErrorKey = "CreateAccount_NicknameFormatError";
        private const string NicknameOffensiveErrorKey = "CreateAccount_NicknameOffensiveError";
        private const string EmailRequiredSuffix = "_EmailRequiredError";
        private const string EmailCharactersSuffix = "_EmailCharactersError";
        private const string EmailFormatSuffix = "_EmailFormatError";
        private const string EmailDomainSuffix = "_EmailDomainError";
        private const string ChatEmptyErrorKey = "Lobby_ChatEmptyError";
        private const string ChatTooLongErrorKey = "Lobby_ChatTooLongError";
        private const string ChatCharactersErrorKey = "Lobby_ChatCharactersError";

        public static bool CanAcceptTextInput(string proposedText, ValidationInputType inputType)
        {
            bool isAccepted = proposedText != null;

            if (isAccepted && proposedText.Length > EmptyLength)
            {
                isAccepted = IsInputWithinRules(proposedText, inputType);
            }

            return isAccepted;
        }

        private static bool IsInputWithinRules(string proposedText, ValidationInputType inputType)
        {
            bool isAccepted = IsWithinMaximumLength(proposedText, inputType)
                && MatchesAllowedCharacters(proposedText, inputType);

            return isAccepted;
        }

        private static bool IsWithinMaximumLength(string proposedText, ValidationInputType inputType)
        {
            bool isWithinMaximumLength = true;

            if (inputType == ValidationInputType.Nickname)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.NicknameMaximumLength;
            }
            else if (inputType == ValidationInputType.Email)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.EmailMaximumLength;
            }
            else if (inputType == ValidationInputType.PasswordVisible)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.PasswordMaximumLength;
            }
            else if (inputType == ValidationInputType.DigitsOnly)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.VerificationDigitMaximumLength;
            }
            else if (inputType == ValidationInputType.ChatMessage)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.ChatMessageMaximumLength;
            }
            else if (inputType == ValidationInputType.ReportComment)
            {
                isWithinMaximumLength = proposedText.Length <= ValidationConstants.ReportCommentMaximumLength;
            }

            return isWithinMaximumLength;
        }

        private static bool MatchesAllowedCharacters(string proposedText, ValidationInputType inputType)
        {
            bool hasOnlyAllowedCharacters = true;

            if (inputType == ValidationInputType.Nickname)
            {
                hasOnlyAllowedCharacters = ValidationConstants.NicknameFormatRegex.IsMatch(proposedText);
            }
            else if (inputType == ValidationInputType.Email)
            {
                hasOnlyAllowedCharacters = ValidationConstants.EmailInputCharactersRegex.IsMatch(proposedText);
            }
            else if (inputType == ValidationInputType.PasswordVisible
                || inputType == ValidationInputType.ReportComment)
            {
                hasOnlyAllowedCharacters = !ContainsSurrogateOrControl(proposedText);
            }
            else if (inputType == ValidationInputType.DigitsOnly)
            {
                hasOnlyAllowedCharacters = ValidationConstants.DigitsOnlyRegex.IsMatch(proposedText);
            }
            else if (inputType == ValidationInputType.ChatMessage)
            {
                hasOnlyAllowedCharacters = AreAllCharactersInWhitelist(
                    proposedText,
                    ValidationConstants.AllowedChatCharacters);
            }

            return hasOnlyAllowedCharacters;
        }

        internal static bool TryValidateNickname(string nickname, out string errorKey)
        {
            string trimmedNickname = (nickname ?? string.Empty).Trim();
            bool isLengthValid = trimmedNickname.Length >= ValidationConstants.NicknameMinimumLength
                && trimmedNickname.Length <= ValidationConstants.NicknameMaximumLength;
            bool isFormatValid = isLengthValid
                && ValidationConstants.NicknameFormatRegex.IsMatch(trimmedNickname);
            bool isValid = false;
            errorKey = NicknameFormatErrorKey;

            if (isFormatValid)
            {
                if (ContainsForbiddenTerm(trimmedNickname))
                {
                    errorKey = NicknameOffensiveErrorKey;
                }
                else
                {
                    isValid = true;
                    errorKey = string.Empty;
                }
            }

            return isValid;
        }

        internal static bool TryValidateEmail(string email, string screenPrefix, out string errorKey)
        {
            bool isValid = false;
            string trimmedEmail = (email ?? string.Empty).Trim();

            if (string.IsNullOrEmpty(trimmedEmail))
            {
                errorKey = screenPrefix + EmailRequiredSuffix;
            }
            else if (!ValidationConstants.EmailInputCharactersRegex.IsMatch(trimmedEmail))
            {
                errorKey = screenPrefix + EmailCharactersSuffix;
            }
            else if (!IsEmailStructureValid(trimmedEmail))
            {
                errorKey = screenPrefix + EmailFormatSuffix;
            }
            else if (!IsAllowedEmailDomain(trimmedEmail))
            {
                errorKey = screenPrefix + EmailDomainSuffix;
            }
            else
            {
                isValid = true;
                errorKey = string.Empty;
            }

            return isValid;
        }

        public static int CalculatePasswordStrength(string password)
        {
            int strengthScore = InitialStrengthScore;

            if (!string.IsNullOrEmpty(password))
            {
                bool hasValidLength = password.Length >= ValidationConstants.PasswordMinimumLength
                    && password.Length <= ValidationConstants.PasswordMaximumLength;
                if (hasValidLength)
                {
                    strengthScore++;
                }

                if (ValidationConstants.UppercaseLetterRegex.IsMatch(password))
                {
                    strengthScore++;
                }

                if (ValidationConstants.LowercaseLetterRegex.IsMatch(password))
                {
                    strengthScore++;
                }

                if (ValidationConstants.DigitRegex.IsMatch(password))
                {
                    strengthScore++;
                }

                if (ValidationConstants.SpecialCharacterRegex.IsMatch(password))
                {
                    strengthScore++;
                }
            }

            return strengthScore;
        }

        internal static bool MeetsPasswordPolicy(string password)
        {
            bool isStrong = CalculatePasswordStrength(password) >= ValidationConstants.RequiredPasswordStrengthScore;

            return isStrong;
        }

        internal static bool DoPasswordsMatch(string password, string confirmation)
        {
            return password == confirmation;
        }

        public static bool IsValidVerificationCode(string code)
        {
            bool hasExpectedLength = !string.IsNullOrEmpty(code)
                && code.Length == ValidationConstants.VerificationCodeLength;
            bool isValid = hasExpectedLength && ValidationConstants.DigitsOnlyRegex.IsMatch(code);

            return isValid;
        }

        internal static bool TryValidateChatMessage(string messageText, out string trimmedMessage, out string errorKey)
        {
            bool isValid = false;
            trimmedMessage = (messageText ?? string.Empty).Trim();

            if (trimmedMessage.Length < ValidationConstants.ChatMessageMinimumLength)
            {
                errorKey = ChatEmptyErrorKey;
            }
            else if (trimmedMessage.Length > ValidationConstants.ChatMessageMaximumLength)
            {
                errorKey = ChatTooLongErrorKey;
            }
            else if (!AreAllCharactersInWhitelist(trimmedMessage, ValidationConstants.AllowedChatCharacters))
            {
                errorKey = ChatCharactersErrorKey;
            }
            else
            {
                isValid = true;
                errorKey = string.Empty;
            }

            return isValid;
        }

        private static bool IsEmailStructureValid(string trimmedEmail)
        {
            bool isLengthValid = trimmedEmail.Length >= ValidationConstants.EmailMinimumLength
                && trimmedEmail.Length <= ValidationConstants.EmailMaximumLength;
            bool isStructureValid = isLengthValid
                && ValidationConstants.EmailStructureRegex.IsMatch(trimmedEmail);

            return isStructureValid;
        }

        private static bool IsAllowedEmailDomain(string trimmedEmail)
        {
            bool isDomainAllowed = false;
            int atIndex = trimmedEmail.LastIndexOf(AtSymbol);

            if (atIndex > MinimumCharacterIndex && atIndex < trimmedEmail.Length - DomainIndexOffset)
            {
                string domain = trimmedEmail.Substring(atIndex + DomainIndexOffset).ToLowerInvariant();

                foreach (string allowedDomain in ValidationConstants.AllowedEmailDomains)
                {
                    if (domain == allowedDomain)
                    {
                        isDomainAllowed = true;
                    }
                }
            }

            return isDomainAllowed;
        }

        private static bool ContainsForbiddenTerm(string trimmedNickname)
        {
            bool hasForbiddenTerm = false;
            string normalizedNickname = trimmedNickname.ToLowerInvariant();

            foreach (string forbiddenTerm in ValidationConstants.ForbiddenNicknameTerms)
            {
                if (normalizedNickname.Contains(forbiddenTerm))
                {
                    hasForbiddenTerm = true;
                }
            }

            return hasForbiddenTerm;
        }

        private static bool AreAllCharactersInWhitelist(string text, string whitelist)
        {
            bool hasOnlyAllowedCharacters = true;

            foreach (char character in text)
            {
                if (whitelist.IndexOf(character) < MinimumCharacterIndex)
                {
                    hasOnlyAllowedCharacters = false;
                }
            }

            return hasOnlyAllowedCharacters;
        }

        private static bool ContainsSurrogateOrControl(string text)
        {
            bool hasDisallowedCharacter = false;

            foreach (char character in text)
            {
                bool isDisallowed = char.IsSurrogate(character) || IsNonLineBreakControl(character);
                if (isDisallowed)
                {
                    hasDisallowedCharacter = true;
                }
            }

            return hasDisallowedCharacter;
        }


        private static bool IsNonLineBreakControl(char character)
        {
            return char.IsControl(character) && !IsLineBreak(character);
        }

        private static bool IsLineBreak(char character)
        {
            return character == '\r' || character == '\n';
        }
    }
}
