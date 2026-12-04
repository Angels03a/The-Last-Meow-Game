using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    public partial class ServiceImplementation : IUsersManager
    {
        public OperationResult RequestAccountVerificationCode(
            PlayerAccountRegistration playerAccountRegistration,
            string cultureCode)
        {
            OperationResult operationResult = ExecuteWithSystemFault(
                RequestVerificationCode, "Memoria insuficiente al solicitar el código de verificación.");

            OperationResult RequestVerificationCode()
            {
                return _playerAccountRegistrationService.RequestVerificationCode(
                    playerAccountRegistration,
                    cultureCode);
            }

            return operationResult;
        }

        public OperationResult CompletePlayerAccountRegistration(PlayerAccountRegistration playerAccountRegistration,
            string verificationCode)
        {
            OperationResult operationResult = ExecuteWithSystemFault(
                CompleteRegistration, "Memoria insuficiente al completar el registro de la cuenta.");

            OperationResult CompleteRegistration()
            {
                return _playerAccountRegistrationService.CompleteRegistration(
                    playerAccountRegistration,
                    verificationCode);
            }

            return operationResult;
        }

        public OperationResult ResendAccountVerificationCode(string email, string cultureCode)
        {
            OperationResult operationResult = ExecuteWithSystemFault(
                ResendVerificationCode, "Memoria insuficiente al reenviar el código de verificación.");

            OperationResult ResendVerificationCode()
            {
                return _playerAccountRegistrationService.ResendVerificationCode(email, cultureCode);
            }

            return operationResult;
        }

        public SessionRecovery GetRecoveryContext(string sessionToken)
        {
            SessionRecovery result = ExecuteWithSystemFault(
                RecoverSession, "Memoria insuficiente al consultar el contexto de recuperación.");

            SessionRecovery RecoverSession()
            {
                ResultWithNotification<SessionRecovery> recovery =
                    _sessionRegistry.GetRecoveryContext(sessionToken);
                SafeNotifyAll(recovery.Notifications);
                return recovery.OperationResult;
            }

            return result;
        }

        public OperationResult CheckSession(string sessionToken)
        {
            OperationResult result = ExecuteWithSystemFault(
                ValidateSession, "Memoria insuficiente al comprobar la sesión.");

            OperationResult ValidateSession()
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                bool isValid = _sessionRegistry.TryFindSessionByToken(sessionToken, out _);
                string errorKey = ErrorKeys.Common.InvalidSession;
                if (isValid)
                {
                    errorKey = string.Empty;
                }

                return new OperationResult
                {
                    IsSuccess = isValid,
                    ErrorKey = errorKey
                };
            }

            return result;
        }

        public SessionTermination LogOut(string sessionToken)
        {
            SessionTermination result = ExecuteWithSystemFault(
                EndSession, "Memoria insuficiente al cerrar la sesión.");

            SessionTermination EndSession()
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                bool wasRevoked = _sessionRegistry.TryLogOut(sessionToken, out SessionEnd sessionEnd,
                    out bool hasActiveParticipation);
                if (wasRevoked)
                {
                    SafeNotifyAll(Helpers.SessionNotificationHelper.CreateSessionEndNotifications(sessionEnd));
                }

                string errorKey = ErrorKeys.Common.InvalidSession;
                if (wasRevoked)
                {
                    errorKey = string.Empty;
                }
                else if (hasActiveParticipation)
                {
                    errorKey = ErrorKeys.Common.LogOutActiveMatch;
                }

                return new SessionTermination
                {
                    IsSuccess = wasRevoked,
                    ErrorKey = errorKey
                };
            }

            return result;
        }

        public SessionAuthentication LogIn(LogInCredentials operationLogInRequest)
        {
            SessionAuthentication result = ExecuteWithSystemFault(
                AuthenticatePlayer, "Memoria insuficiente durante el inicio de sesión.");

            SessionAuthentication AuthenticatePlayer()
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                ResultWithNotification<SessionAuthentication> loginResult =
                    _playerLogInService.LogIn(operationLogInRequest);

                SafeNotifyAll(loginResult.Notifications);

                return loginResult.OperationResult;
            }

            return result;
        }

        public PlayerProfile GetPlayerProfile(string sessionToken)
        {
            PlayerProfile profileResult = ExecuteWithSystemFault(
                ReadProfile, "Memoria insuficiente en el servidor al obtener un perfil.");

            PlayerProfile ReadProfile()
            {
                return _playerProfileService.GetProfile(sessionToken);
            }

            return profileResult;
        }

        public OperationResult UpdatePlayerProfile(PlayerProfileChanges updateProfileRequest)
        {
            OperationResult updateResult = ExecuteWithSystemFault(
                UpdateProfile, "Memoria insuficiente en el servidor al actualizar un perfil.");

            OperationResult UpdateProfile()
            {
                return _playerProfileService.UpdateProfile(updateProfileRequest);
            }

            return updateResult;
        }
    }
}
