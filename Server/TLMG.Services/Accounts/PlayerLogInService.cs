using System;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Helpers;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Accounts
{
    public class PlayerLogInService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PlayerLogInService));

        private readonly IPlayerRepository _playerRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ISessionRegistry _sessionRegistry;
        private readonly ReportService _reportService;

        public PlayerLogInService(
            IPlayerRepository playerRepository,
            IPasswordHasher passwordHasher,
            ISessionRegistry sessionRegistry, ReportService reportService)
        {
            _playerRepository = playerRepository;
            _passwordHasher = passwordHasher;
            _sessionRegistry = sessionRegistry;
            _reportService = reportService;
        }

        public ResultWithNotification<SessionAuthentication> LogIn(LogInCredentials operationLogInRequest)
        {
            SessionAuthentication operationLogInResult = new SessionAuthentication
            {
                ErrorKey = ErrorKeys.Login.IncompleteFields,
                UserId = ValidationRules.NoUserId,
                SessionToken = null,
                Nickname = null
            };
            SessionEnd replacedSession = null;
            PlayerLogin playerLogin = new PlayerLogin();

            if (operationLogInRequest != null)
            {
                playerLogin.Email = AccountFieldValidator.NormalizeEmail(operationLogInRequest.Email);
                playerLogin.Password = operationLogInRequest.Password;
            }

            string validationErrorKey;
            if (PlayerLogInValidator.TryValidateLogIn(playerLogin, out validationErrorKey))
            {
                lock (_reportService.AccountStateSynchronizationRoot)
                {
                    PlayerCredentials credentials = _playerRepository.FindCredentialsByEmail(playerLogin.Email);
                    string authenticationErrorKey;

                    if (TryAuthenticatePlayer(credentials, playerLogin.Password, out authenticationErrorKey))
                    {
                        PlayerSession newSession = PlayerSession.CreateRegistered(
                            credentials.UserId, credentials.Nickname, credentials.AvatarKey);
                        bool wasStarted = _sessionRegistry.TryStartRegisteredSession(
                            newSession, out string sessionToken, out replacedSession);

                        if (wasStarted && !string.IsNullOrWhiteSpace(sessionToken))
                        {
                            operationLogInResult.IsSuccess = true;
                            operationLogInResult.ErrorKey = string.Empty;
                            operationLogInResult.SessionToken = sessionToken;
                            operationLogInResult.UserId = credentials.UserId;
                            operationLogInResult.Nickname = credentials.Nickname;
                            _log.InfoFormat("El jugador {0} inició sesión.", credentials.UserId);
                        }
                        else
                        {
                            operationLogInResult.ErrorKey = ErrorKeys.Common.Unexpected;
                            _log.Error("No se obtuvo un token válido al iniciar la sesión.");
                        }
                    }
                    else
                    {
                        operationLogInResult.ErrorKey = authenticationErrorKey;
                    }
                }
            }
            else
            {
                operationLogInResult.ErrorKey = validationErrorKey;
            }

            ResultWithNotification<SessionAuthentication> loginResult =
                new ResultWithNotification<SessionAuthentication>(operationLogInResult,
                    SessionNotificationHelper.CreateReplacedSessionNotifications(replacedSession));

            return loginResult;
        }

        private bool TryAuthenticatePlayer(PlayerCredentials credentials, string password, out string errorKey)
        {
            bool isAuthenticated = false;
            errorKey = ErrorKeys.Login.DataModel;

            if (credentials == null)
            {
                _log.Warn("La consulta de credenciales no devolvió resultado.");
            }
            else if (credentials.Status == CredentialsLookupStatus.NotFound)
            {
                errorKey = ErrorKeys.Login.InvalidCredentials;
            }
            else if (credentials.Status == CredentialsLookupStatus.Found)
            {
                bool hasPlayerIdentity = credentials.UserId > ValidationRules.NoUserId
                    && !string.IsNullOrWhiteSpace(credentials.Nickname);

                if (hasPlayerIdentity
                    && !string.IsNullOrWhiteSpace(credentials.PasswordHash))
                {
                    isAuthenticated = TryVerifyKnownPlayer(credentials, password, out errorKey);
                }
                else
                {
                    _log.Warn("La consulta de credenciales devolvió datos incompletos.");
                }
            }
            else if (credentials.Status != CredentialsLookupStatus.DataFailure)
            {
                _log.Warn("La consulta de credenciales devolvió un estado desconocido.");
            }

            return isAuthenticated;
        }

        private bool TryVerifyKnownPlayer(PlayerCredentials credentials, string password, out string errorKey)
        {
            bool isAuthenticated = false;
            errorKey = ErrorKeys.Login.InvalidCredentials;
            bool isPasswordValid = _passwordHasher.VerifyPassword(password, credentials.PasswordHash);
            if (isPasswordValid)
            {
                SuspensionLiftStatus status = _reportService.CheckAccountState(credentials.UserId);

                bool isActive = credentials.State == ValidationRules.ActiveUserState
                    && status == SuspensionLiftStatus.NotSuspended;
                bool wasSuspensionLifted = credentials.State == ValidationRules.SuspendedUserState
                    && status == SuspensionLiftStatus.Lifted;

                if (isActive || wasSuspensionLifted)
                {
                    bool wasLogInTimeUpdated = _playerRepository.UpdateLastLogInTime(
                        credentials.UserId, DateTime.UtcNow);
                    if (wasLogInTimeUpdated)
                    {
                        isAuthenticated = true;
                        errorKey = string.Empty;
                    }
                    else
                    {
                        errorKey = ErrorKeys.Login.DataModel;
                    }
                }
                else if (credentials.State == ValidationRules.BannedUserState
                    && status == SuspensionLiftStatus.NotSuspended)
                {
                    errorKey = FindSanctionErrorKey(SuspensionLiftStatus.Banned);
                }
                else if (status != SuspensionLiftStatus.NotSuspended)
                {
                    errorKey = FindSanctionErrorKey(status);
                }
            }
            else
            {
                _log.WarnFormat("Inicio de sesión rechazado para el jugador {0}.", credentials.UserId);
            }

            return isAuthenticated;
        }

        private static string FindSanctionErrorKey(SuspensionLiftStatus status)
        {
            const string AccountSuspendedErrorKey = "Login_AccountSuspendedError";
            const string AccountBannedErrorKey = "Login_AccountBannedError";
            string errorKey = ErrorKeys.Login.DataModel;

            if (status == SuspensionLiftStatus.StillSuspended)
            {
                errorKey = AccountSuspendedErrorKey;
            }
            else if (status == SuspensionLiftStatus.Banned)
            {
                errorKey = AccountBannedErrorKey;
            }

            return errorKey;
        }
    }
}