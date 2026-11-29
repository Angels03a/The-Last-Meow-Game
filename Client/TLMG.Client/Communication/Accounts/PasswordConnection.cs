using System;
using System.ServiceModel;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class PasswordConnection : IPasswordConnection
    {
        private const string PasswordConnectionErrorKey = "Password_NetworkError";
        private const string PasswordUnexpectedErrorKey = "Password_DataModelError";
        private const string PasswordInvalidSessionErrorKey = "Common_InvalidSessionError";

        private static readonly ILog _log = LogManager.GetLogger(typeof(PasswordConnection));
        private readonly IRegisteredSessionContext _session;

        internal PasswordConnection(IRegisteredSessionContext session)
        {
            _session = session;
        }

        public OperationResult ChangePassword(string currentPassword, string newPassword)
        {
            OperationResult changeResult;

            if (_session.HasRegisteredSession)
            {
                OperationChangePasswordRequest changeRequest = new OperationChangePasswordRequest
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

                changeResult = SendPasswordManagerRequest(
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

            OperationResult requestResult = SendPasswordManagerRequest(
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

            OperationResult verifyResult = SendPasswordManagerRequest(
                SendCodeVerification,
                "verificar el código de recuperación");

            return verifyResult;
        }

        public OperationResult ResetPassword(string email, string verificationCode, string newPassword)
        {
            OperationResetPasswordRequest resetRequest = new OperationResetPasswordRequest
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

            OperationResult resetResult = SendPasswordManagerRequest(
                SendPasswordReset,
                "restablecer la contraseña");

            return resetResult;
        }

        private static OperationResult SendPasswordManagerRequest(
            Func<PasswordManagerClient, OperationResult> sendRequest,
            string requestDescription)
        {
            PasswordManagerClient passwordClient = null;
            OperationResult requestResult;

            try
            {
                passwordClient = new PasswordManagerClient();
                requestResult = sendRequest(passwordClient);
            }
            catch (FaultException<SystemFault> systemFault)
            {
                _log.Error(
                    string.Format(
                        "El servidor reportó un error de infraestructura al {0}: {1}",
                        requestDescription,
                        systemFault.Detail.SystemErrorMessage),
                    systemFault);
                requestResult = OperationResultNormalizer.CreateFailure<OperationResult>(PasswordUnexpectedErrorKey);
            }
            catch (FaultException faultException)
            {
                _log.Error(
                    string.Format("El servidor devolvió una falla inesperada al {0}.", requestDescription),
                    faultException);
                requestResult = OperationResultNormalizer.CreateFailure<OperationResult>(PasswordUnexpectedErrorKey);
            }
            catch (CommunicationException communicationException)
            {
                _log.Error(string.Format("Error de comunicación al {0}.", requestDescription), communicationException);
                requestResult = OperationResultNormalizer.CreateFailure<OperationResult>(PasswordConnectionErrorKey);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error(string.Format("Se agotó el tiempo al {0}.", requestDescription), timeoutException);
                requestResult = OperationResultNormalizer.CreateFailure<OperationResult>(PasswordConnectionErrorKey);
            }
            finally
            {
                ChannelCloser.Close(passwordClient);
            }

            requestResult = OperationResultNormalizer.Normalize(requestResult, PasswordUnexpectedErrorKey,
                requestDescription);

            return requestResult;
        }
    }
}