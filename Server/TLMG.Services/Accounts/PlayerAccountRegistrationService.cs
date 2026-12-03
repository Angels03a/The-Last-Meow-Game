using System.Security.Cryptography;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;

namespace TLMG.Services.Accounts
{
    public class PlayerAccountRegistrationService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PlayerAccountRegistrationService));

        private readonly IPlayerRepository _playerRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly AccountVerificationDispatcher _verificationDispatcher;

        public PlayerAccountRegistrationService(
            IPlayerRepository playerRepository,
            IPasswordHasher passwordHasher,
            AccountVerificationDispatcher verificationDispatcher)
        {
            _playerRepository = playerRepository;
            _passwordHasher = passwordHasher;
            _verificationDispatcher = verificationDispatcher;
        }

        public OperationResult RequestVerificationCode(PlayerAccountRegistration playerAccountRegistration,
            string cultureCode)
        {
            PlayerRegistration playerRegistration = null;

            if (playerAccountRegistration != null)
            {
                playerRegistration = new PlayerRegistration
                {
                    Nickname = playerAccountRegistration.Nickname,
                    Email = AccountFieldValidator.NormalizeEmail(playerAccountRegistration.Email),
                    Password = playerAccountRegistration.Password,
                    HasAcceptedTerms = playerAccountRegistration.HasAcceptedTerms
                };
            }

            bool isValid = PlayerAccountRegistrationValidator.TryValidateAccountPlayerRegistration(
                playerRegistration, out string validationErrorKey);
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = validationErrorKey
            };

            if (isValid)
            {
                result = CheckAccountAvailability(playerRegistration.Email, playerRegistration.Nickname);

                if (result.IsSuccess)
                {
                    result = CreatePendingAndSendCode(playerRegistration, cultureCode);
                }
            }

            return result;
        }

        public OperationResult CompleteRegistration(PlayerAccountRegistration playerAccountRegistration,
            string verificationCode)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.CreateAccount.IncompleteFields
            };

            if (playerAccountRegistration != null && !string.IsNullOrWhiteSpace(playerAccountRegistration.Email))
            {
                if (string.IsNullOrWhiteSpace(verificationCode))
                {
                    result.ErrorKey = ErrorKeys.Verification.IncorrectCode;
                }
                else
                {
                    string normalizedEmail = AccountFieldValidator.NormalizeEmail(playerAccountRegistration.Email);
                    result = FindPendingRegistration(normalizedEmail, out PendingRegistrationRecord pendingRecord);

                    if (result.IsSuccess)
                    {
                        result = VerifyCodeAndFinalizePlayer(pendingRecord, verificationCode.Trim());
                    }
                }
            }

            return result;
        }

        public OperationResult ResendVerificationCode(string email, string cultureCode)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.CreateAccount.EmailFormat
            };

            if (!string.IsNullOrWhiteSpace(email))
            {
                string normalizedEmail = AccountFieldValidator.NormalizeEmail(email);
                result = FindPendingRegistration(normalizedEmail, out PendingRegistrationRecord pendingRecord);

                if (result.IsSuccess && !_verificationDispatcher.SendRegistrationCode(
                    pendingRecord.PendingId, normalizedEmail, cultureCode))
                {
                    result.IsSuccess = false;
                    result.ErrorKey = ErrorKeys.CreateAccount.DataModel;
                }
            }

            return result;
        }

        private OperationResult CreatePendingAndSendCode(PlayerRegistration playerRegistration, string cultureCode)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            if (_verificationDispatcher == null)
            {
                _log.Error("El despachador de códigos de verificación no está configurado.");
            }
            else
            {
                string passwordHash = null;
                bool wasHashCreated = false;

                try
                {
                    passwordHash = _passwordHasher.HashPassword(playerRegistration.Password);
                    wasHashCreated = true;
                }
                catch (CryptographicException cryptographicException)
                {
                    _log.Error("Falló el hash de la contraseña al crear el registro pendiente.",
                        cryptographicException);
                }

                if (wasHashCreated)
                {
                    result.ErrorKey = ErrorKeys.CreateAccount.DataModel;
                    int? pendingId = _verificationDispatcher.SavePendingRegistration(
                        playerRegistration.Nickname, playerRegistration.Email, passwordHash);

                    if (pendingId.HasValue && _verificationDispatcher.SendRegistrationCode(
                        pendingId.Value, playerRegistration.Email, cultureCode))
                    {
                        result.IsSuccess = true;
                        result.ErrorKey = string.Empty;
                    }
                }
            }

            return result;
        }

        private OperationResult FindPendingRegistration(string normalizedEmail, out PendingRegistrationRecord record)
        {
            record = null;
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            if (_verificationDispatcher == null)
            {
                _log.Error("El despachador de códigos de verificación no está configurado.");
            }
            else
            {
                PlayerExistenceLookupStatus status = _verificationDispatcher.FindValidPendingRegistration(
                    normalizedEmail, out record);
                result.ErrorKey = ErrorKeys.CreateAccount.DataModel;

                if (status == PlayerExistenceLookupStatus.Exists && record != null)
                {
                    result.IsSuccess = true;
                    result.ErrorKey = string.Empty;
                }
                else if (status == PlayerExistenceLookupStatus.NotFound)
                {
                    result.ErrorKey = ErrorKeys.Verification.ExpiredCode;
                }
            }

            return result;
        }

        private OperationResult VerifyCodeAndFinalizePlayer(PendingRegistrationRecord pendingRecord, string plainCode)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.CreateAccount.DataModel
            };
            VerificationCodeValidationResult validationResult =
                _verificationDispatcher.ValidateRegistrationCode(pendingRecord.PendingId, plainCode);

            if (validationResult == null)
            {
                _log.Warn("La validación del código de registro no devolvió resultado.");
            }
            else if (validationResult.Status == VerificationCodeStatus.Valid)
            {
                result = FinalizePlayer(pendingRecord);
            }
            else
            {
                result.ErrorKey = VerificationCodeErrors.Resolve(
                    validationResult.Status, ErrorKeys.CreateAccount.DataModel);

                if (validationResult.Status != VerificationCodeStatus.Invalid
                    && validationResult.Status != VerificationCodeStatus.TooManyAttempts
                    && validationResult.Status != VerificationCodeStatus.Expired
                    && validationResult.Status != VerificationCodeStatus.NoActiveCode)
                {
                    _log.ErrorFormat("Estado de validación no reconocido: {0}.", validationResult.Status);
                }
            }

            return result;
        }

        private OperationResult FinalizePlayer(PendingRegistrationRecord pendingRecord)
        {
            OperationResult result = CheckAccountAvailability(pendingRecord.Email, pendingRecord.Nickname);

            if (result.IsSuccess)
            {
                bool wasCreated = _playerRepository.CreatePlayer(
                    pendingRecord.Nickname, pendingRecord.Email, pendingRecord.PasswordHash);

                if (wasCreated)
                {
                    _verificationDispatcher.DeletePendingRegistration(pendingRecord.PendingId);
                }
                else
                {
                    result.IsSuccess = false;
                    result.ErrorKey = ErrorKeys.CreateAccount.DataModel;
                }
            }

            return result;
        }

        private OperationResult CheckAccountAvailability(string email, string nickname)
        {
            OperationResult result = ResolveExistenceResult(
                _playerRepository.FindEmailExistenceStatus(email), ErrorKeys.CreateAccount.EmailTaken);

            if (result.IsSuccess)
            {
                result = ResolveExistenceResult(
                    _playerRepository.FindNicknameExistenceStatus(nickname), ErrorKeys.CreateAccount.NicknameTaken);
            }

            return result;
        }

        private static OperationResult ResolveExistenceResult(PlayerExistenceLookupStatus status, string takenErrorKey)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.CreateAccount.DataModel
            };

            if (status == PlayerExistenceLookupStatus.NotFound)
            {
                result.IsSuccess = true;
                result.ErrorKey = string.Empty;
            }
            else if (status == PlayerExistenceLookupStatus.Exists)
            {
                result.ErrorKey = takenErrorKey;
            }
            else if (status != PlayerExistenceLookupStatus.DataFailure)
            {
                _log.Warn("La consulta de existencia de cuenta devolvió un estado desconocido.");
            }

            return result;
        }
    }
}