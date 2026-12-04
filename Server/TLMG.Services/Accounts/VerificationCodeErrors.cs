using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Accounts
{
    internal static class VerificationCodeErrors
    {
        internal static string Resolve(VerificationCodeStatus status, string dataFailureKey)
        {
            TryResolve(status, dataFailureKey, out string errorKey);

            return errorKey;
        }

        internal static bool TryResolve(VerificationCodeStatus status, string dataFailureKey, out string errorKey)
        {
            bool isRecognized = true;
            errorKey = dataFailureKey;

            if (status == VerificationCodeStatus.Valid)
            {
                errorKey = string.Empty;
            }
            else if (status == VerificationCodeStatus.Invalid)
            {
                errorKey = ErrorKeys.Verification.IncorrectCode;
            }
            else if (status == VerificationCodeStatus.TooManyAttempts)
            {
                errorKey = ErrorKeys.Verification.AttemptsExhausted;
            }
            else if (status == VerificationCodeStatus.Expired || status == VerificationCodeStatus.NoActiveCode)
            {
                errorKey = ErrorKeys.Verification.ExpiredCode;
            }
            else
            {
                isRecognized = false;
            }

            return isRecognized;
        }
    }
}
