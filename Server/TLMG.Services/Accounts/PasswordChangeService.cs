using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Sessions;

namespace TLMG.Services.Accounts
{
    public class PasswordChangeService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PasswordChangeService));

        private readonly IPasswordRepository _passwordRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ISessionAuthorizer _sessionAuthorizer;

        public PasswordChangeService(
            IPasswordRepository passwordRepository,
            IPasswordHasher passwordHasher,
            ISessionAuthorizer sessionAuthorizer)
        {
            _passwordRepository = passwordRepository;
            _passwordHasher = passwordHasher;
            _sessionAuthorizer = sessionAuthorizer;
        }

        public OperationResult ChangePassword(PasswordChange changePasswordRequest)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            if (changePasswordRequest != null)
            {
                bool isPasswordValid = PasswordChangeValidator.TryValidateNewPassword(
                    changePasswordRequest.NewPassword, out string validationErrorKey);

                if (isPasswordValid)
                {
                    result = ChangeForSession(changePasswordRequest);
                }
                else
                {
                    result.ErrorKey = validationErrorKey;
                }
            }

            return result;
        }

        private OperationResult ChangeForSession(PasswordChange changePasswordRequest)
        {
            SessionAuthorization authorization = _sessionAuthorizer.Authorize(
                changePasswordRequest.SessionToken, SystemPermission.ChangePassword);
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = authorization.ErrorKey
            };

            if (authorization.Status == AuthorizationStatus.Granted)
            {
                PasswordHashLookup hashLookup = _passwordRepository.FindPasswordHashByUserId(authorization.UserId);

                if (hashLookup == null)
                {
                    _log.Warn("La consulta de credenciales devolvió un resultado nulo.");
                    result.ErrorKey = ErrorKeys.Password.DataModel;
                }
                else if (hashLookup.Status == CredentialsLookupStatus.Found
                    && !string.IsNullOrWhiteSpace(hashLookup.PasswordHash))
                {
                    result = VerifyAndChange(authorization.UserId, hashLookup.PasswordHash, changePasswordRequest);
                }
                else
                {
                    result.ErrorKey = ResolveLookupErrorKey(hashLookup.Status);

                    if (hashLookup.Status != CredentialsLookupStatus.NotFound
                        && hashLookup.Status != CredentialsLookupStatus.DataFailure)
                    {
                        _log.Warn("La consulta de credenciales devolvió un resultado inválido.");
                    }
                }
            }

            return result;
        }

        private OperationResult VerifyAndChange(int userId, string storedHash, PasswordChange changePasswordRequest)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Password.CurrentPasswordIncorrect
            };

            if (!string.IsNullOrEmpty(changePasswordRequest.CurrentPassword)
                && _passwordHasher.VerifyPassword(changePasswordRequest.CurrentPassword, storedHash))
            {
                if (_passwordHasher.VerifyPassword(changePasswordRequest.NewPassword, storedHash))
                {
                    result.ErrorKey = ErrorKeys.Password.SamePassword;
                }
                else
                {
                    string newHash = _passwordHasher.HashPassword(changePasswordRequest.NewPassword);
                    PasswordChangeStatus changeStatus = _passwordRepository.ChangePassword(userId, storedHash, newHash);
                    result.IsSuccess = changeStatus == PasswordChangeStatus.Changed;
                    result.ErrorKey = ResolveChangeErrorKey(changeStatus);

                    if (result.IsSuccess)
                    {
                        _log.InfoFormat("El jugador {0} cambió su contraseña.", userId);
                    }
                }
            }
            else
            {
                _log.WarnFormat("Cambio de contraseña rechazado para el jugador {0}.", userId);
            }

            return result;
        }

        private static string ResolveLookupErrorKey(CredentialsLookupStatus lookupStatus)
        {
            string errorKey = ErrorKeys.Password.DataModel;

            if (lookupStatus == CredentialsLookupStatus.NotFound)
            {
                errorKey = ErrorKeys.Common.InvalidSession;
            }

            return errorKey;
        }

        private static string ResolveChangeErrorKey(PasswordChangeStatus changeStatus)
        {
            string errorKey = ErrorKeys.Password.DataModel;

            if (changeStatus == PasswordChangeStatus.Changed)
            {
                errorKey = string.Empty;
            }
            else if (changeStatus == PasswordChangeStatus.StaleCredentials)
            {
                errorKey = ErrorKeys.Password.CurrentPasswordIncorrect;
            }
            else if (changeStatus == PasswordChangeStatus.UserNotFound)
            {
                errorKey = ErrorKeys.Common.InvalidSession;
            }
            else if (changeStatus != PasswordChangeStatus.DataFailure)
            {
                _log.Warn("La escritura de credenciales devolvió un estado desconocido.");
            }

            return errorKey;
        }
    }
}