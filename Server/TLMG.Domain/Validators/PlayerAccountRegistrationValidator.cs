using TLMG.Domain.Constants;
using TLMG.Domain.Entities;

namespace TLMG.Domain.Validators
{
    public static class PlayerAccountRegistrationValidator
    {
        public static bool TryValidateAccountPlayerRegistration(PlayerRegistration playerRegistration,
            out string errorKey)
        {
            bool isValid = false;
            errorKey = ErrorKeys.CreateAccount.IncompleteFields;

            if (playerRegistration != null && TryValidateFields(playerRegistration, out errorKey))
            {
                if (playerRegistration.HasAcceptedTerms)
                {
                    isValid = true;
                }
                else
                {
                    errorKey = ErrorKeys.CreateAccount.Terms;
                }
            }

            return isValid;
        }

        public static bool TryValidateNickname(string nickname, out string errorKey)
        {
            bool isValid = AccountFieldValidator.IsNicknameValid(nickname);
            errorKey = string.Empty;

            if (!isValid)
            {
                errorKey = ErrorKeys.CreateAccount.NicknameFormat;
            }

            return isValid;
        }

        public static bool TryValidateEmail(string email, out string errorKey)
        {
            bool isValid = AccountFieldValidator.IsEmailValid(email);
            errorKey = string.Empty;

            if (!isValid)
            {
                errorKey = ErrorKeys.CreateAccount.EmailFormat;
            }

            return isValid;
        }

        public static bool TryValidatePassword(string password, out string errorKey)
        {
            bool isLengthValid = AccountFieldValidator.IsLengthInRange(
                password,
                ValidationRules.PasswordMinimumLength,
                ValidationRules.PasswordMaximumLength);
            bool isValid = isLengthValid && HasRequiredCharacterTypes(password);
            errorKey = string.Empty;

            if (!isValid)
            {
                errorKey = ErrorKeys.CreateAccount.PasswordPolicy;
            }

            return isValid;
        }

        private static bool TryValidateFields(PlayerRegistration playerRegistration, out string errorKey)
        {
            bool hasValidFields = TryValidateNickname(playerRegistration.Nickname, out errorKey)
                && TryValidateEmail(playerRegistration.Email, out errorKey)
                && TryValidatePassword(playerRegistration.Password, out errorKey);

            return hasValidFields;
        }

        private static bool HasRequiredCharacterTypes(string password)
        {
            bool hasUppercase = false;
            bool hasLowercase = false;
            bool hasDigit = false;
            bool hasSpecialCharacter = false;

            foreach (char character in password)
            {
                if (char.IsUpper(character))
                {
                    hasUppercase = true;
                }
                else if (char.IsLower(character))
                {
                    hasLowercase = true;
                }
                else if (char.IsDigit(character))
                {
                    hasDigit = true;
                }
                else if (!char.IsLetterOrDigit(character))
                {
                    hasSpecialCharacter = true;
                }
            }

            bool hasAllTypes = hasUppercase && hasLowercase && hasDigit && hasSpecialCharacter;

            return hasAllTypes;
        }
    }
}