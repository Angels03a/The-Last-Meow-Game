using TLMG.Domain.Constants;

namespace TLMG.Domain.Validators
{
    public static class PasswordChangeValidator
    {
        public static bool TryValidateNewPassword(string newPassword, out string errorKey)
        {
            bool isValid = PlayerAccountRegistrationValidator.TryValidatePassword(newPassword, out _);
            errorKey = string.Empty;

            if (!isValid)
            {
                errorKey = ErrorKeys.Password.PolicyNotMet;
            }

            return isValid;
        }
    }
}