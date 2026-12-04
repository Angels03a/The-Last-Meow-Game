using TLMG.Contracts;
using TLMG.Contracts.DataContracts;

namespace TLMG.Services
{
    public partial class ServiceImplementation : IPasswordManager
    {
        public OperationResult ChangePassword(PasswordChange changePasswordRequest)
        {
            OperationResult changePasswordResult = ExecuteWithSystemFault(
                ChangePlayerPassword, "Memoria insuficiente al cambiar una contraseña.");

            OperationResult ChangePlayerPassword()
            {
                return _passwordChangeService.ChangePassword(changePasswordRequest);
            }

            return changePasswordResult;
        }

        public OperationResult RequestPasswordResetCode(string email, string cultureCode)
        {
            OperationResult passwordResetCodeRequest = ExecuteWithSystemFault(
                RequestResetCode, "Memoria insuficiente al solicitar el código de recuperación.");

            OperationResult RequestResetCode()
            {
                return _passwordRecoveryService.RequestResetCode(email, cultureCode);
            }

            return passwordResetCodeRequest;
        }

        public OperationResult VerifyPasswordResetCode(string email, string verificationCode)
        {
            OperationResult verificationPasswordResetCode = ExecuteWithSystemFault(
                VerifyResetCode, "Memoria insuficiente al verificar el código de recuperación.");

            OperationResult VerifyResetCode()
            {
                return _passwordRecoveryService.VerifyResetCode(email, verificationCode);
            }

            return verificationPasswordResetCode;
        }

        public OperationResult ResetPassword(PasswordReset resetPasswordRequest)
        {
            OperationResult resetPassword = ExecuteWithSystemFault(
                ResetPlayerPassword, "Memoria insuficiente al restablecer una contraseña.");

            OperationResult ResetPlayerPassword()
            {
                return _passwordRecoveryService.ResetPassword(resetPasswordRequest);
            }

            return resetPassword;
        }
    }
}