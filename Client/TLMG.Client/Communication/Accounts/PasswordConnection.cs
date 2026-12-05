using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class PasswordConnection : IPasswordConnection
    {
        private const string PasswordConnectionErrorKey = "Password_NetworkError";
        private const string PasswordUnexpectedErrorKey = "Password_DataModelError";
        private const string PasswordInvalidSessionErrorKey = "Common_InvalidSessionError";

        private readonly IRegisteredSessionContext _session;
        private readonly RequestSender _requestSender;

        internal PasswordConnection(IRegisteredSessionContext session, Action notifyTransportFailure)
        {
            _session = session;
            _requestSender = new RequestSender(PasswordConnectionErrorKey, PasswordUnexpectedErrorKey,
                notifyTransportFailure);
        }

        public OperationResult ChangePassword(string currentPassword, string newPassword)
        {
            OperationResult changeResult;

            if (_session.HasRegisteredSession)
            {
                PasswordChange changeRequest = new PasswordChange
                {
                    SessionToken = _session.SessionToken,
                    CurrentPassword = currentPassword,
                    NewPassword = newPassword
                };

                OperationResult SendChangePassword(PasswordManagerClient passwordClient)
                {
                    OperationResult result = passwordClient.ChangePassword(changeRequest);

                    return result;
                }

                changeResult = _requestSender.Send<PasswordManagerClient, OperationResult>(
                    SendChangePassword,
                    "cambiar la contraseña");
            }
            else
            {
                changeResult = OperationResultNormalizer.CreateFailure<OperationResult>(
                    PasswordInvalidSessionErrorKey);
            }

            return changeResult;
        }

        public OperationResult RequestPasswordResetCode(string email, string cultureCode)
        {
            OperationResult SendResetCode(PasswordManagerClient passwordClient)
            {
                OperationResult result = passwordClient.RequestPasswordResetCode(email, cultureCode);

                return result;
            }

            OperationResult requestResult = _requestSender.Send<PasswordManagerClient, OperationResult>(
                SendResetCode,
                "solicitar el código de recuperación");

            return requestResult;
        }

        public OperationResult VerifyPasswordResetCode(string email, string verificationCode)
        {
            OperationResult SendCodeVerification(PasswordManagerClient passwordClient)
            {
                OperationResult result = passwordClient.VerifyPasswordResetCode(email, verificationCode);

                return result;
            }

            OperationResult verifyResult = _requestSender.Send<PasswordManagerClient, OperationResult>(
                SendCodeVerification,
                "verificar el código de recuperación");

            return verifyResult;
        }

        public OperationResult ResetPassword(string email, string verificationCode, string newPassword)
        {
            PasswordReset resetRequest = new PasswordReset
            {
                Email = email,
                VerificationCode = verificationCode,
                NewPassword = newPassword
            };

            OperationResult SendPasswordReset(PasswordManagerClient passwordClient)
            {
                OperationResult result = passwordClient.ResetPassword(resetRequest);

                return result;
            }

            OperationResult resetResult = _requestSender.Send<PasswordManagerClient, OperationResult>(
                SendPasswordReset,
                "restablecer la contraseña");

            return resetResult;
        }
    }
}