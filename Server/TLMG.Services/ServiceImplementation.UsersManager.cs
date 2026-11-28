using System;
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
            OperationResult operationResult;

            try
            {
                operationResult =
                    _playerAccountRegistrationService.RequestVerificationCode(
                        playerAccountRegistration,
                        cultureCode);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al solicitar el código de verificación.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return operationResult;
        }

        public OperationResult CompletePlayerAccountRegistration(PlayerAccountRegistration playerAccountRegistration,
            string verificationCode)
        {
            OperationResult operationResult;

            try
            {
                operationResult =
                    _playerAccountRegistrationService.CompleteRegistration(
                        playerAccountRegistration,
                        verificationCode);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al completar el registro de la cuenta.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return operationResult;
        }

        public OperationResult ResendAccountVerificationCode(string email, string cultureCode)
        {
            OperationResult operationResult;

            try
            {
                operationResult =
                    _playerAccountRegistrationService.ResendVerificationCode(email, cultureCode);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al reenviar el código de verificación.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return operationResult;
        }

        public OperationRecoveryContextResult GetRecoveryContext(string sessionToken)
        {
            OperationRecoveryContextResult result;

            try
            {
                ResultWithNotification<OperationRecoveryContextResult> recovery =
                    _sessionRegistry.GetRecoveryContext(sessionToken);
                SafeNotifyAll(recovery.Notifications);
                result = recovery.OperationResult;
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al consultar el contexto de recuperación.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return result;
        }

        public OperationResult CheckSession(string sessionToken)
        {
            OperationResult result;

            try
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                bool isValid = _sessionRegistry.TryFindSessionByToken(sessionToken, out _);
                string errorKey = ErrorKeys.Common.InvalidSession;
                if (isValid)
                {
                    errorKey = string.Empty;
                }

                result = new OperationResult
                {
                    IsSuccess = isValid,
                    ErrorKey = errorKey
                };
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al comprobar la sesión.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return result;
        }

        public LogOutResult LogOut(string sessionToken)
        {
            LogOutResult result;

            try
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

                result = new LogOutResult
                {
                    IsSuccess = wasRevoked,
                    ErrorKey = errorKey
                };
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente al cerrar la sesión.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return result;
        }

        public OperationLogInResult LogIn(OperationLogInRequest operationLogInRequest)
        {
            OperationLogInResult result;

            try
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                ResultWithNotification<OperationLogInResult> loginResult =
                    _playerLogInService.LogIn(operationLogInRequest);

                SafeNotifyAll(loginResult.Notifications);

                result = loginResult.OperationResult;
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente durante el inicio de sesión.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return result;
        }

        public OperationPlayerProfileResult GetPlayerProfile(string sessionToken)
        {
            OperationPlayerProfileResult profileResult;

            try
            {
                profileResult = _playerProfileService.GetProfile(sessionToken);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente en el servidor al obtener un perfil.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return profileResult;
        }

        public OperationResult UpdatePlayerProfile(OperationUpdatePlayerProfileRequest updateProfileRequest)
        {
            OperationResult updateResult;

            try
            {
                updateResult = _playerProfileService.UpdateProfile(updateProfileRequest);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente en el servidor al actualizar un perfil.", outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return updateResult;
        }
    }
}
