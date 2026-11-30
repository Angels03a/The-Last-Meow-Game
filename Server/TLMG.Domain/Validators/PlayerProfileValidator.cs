using TLMG.Domain.Constants;
using TLMG.Domain.Entities;

namespace TLMG.Domain.Validators
{
    public static class PlayerProfileValidator
    {
        public static bool TryValidateProfileUpdate(PlayerProfileUpdate profileUpdate, out string errorKey)
        {
            bool isValid = false;
            errorKey = ErrorKeys.Common.Unexpected;

            if (profileUpdate != null)
            {
                if (!AccountFieldValidator.IsNicknameValid(profileUpdate.Nickname))
                {
                    errorKey = ErrorKeys.Profile.NicknameFormat;
                }
                else if (!AvatarCatalog.IsValidKey(profileUpdate.AvatarKey))
                {
                    errorKey = ErrorKeys.Profile.AvatarNotValid;
                }
                else
                {
                    isValid = true;
                    errorKey = string.Empty;
                }
            }

            return isValid;
        }
    }
}