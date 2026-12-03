using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Utilities;

namespace TLMG.Services.Accounts
{
    public class PasswordRecoveryService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PasswordRecoveryService));

        private readonly IPasswordRepository _passwordRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly PasswordResetDispatcher _resetDispatcher;

        public PasswordRecoveryService(
            IPasswordRepository passwordRepository,
            IPasswordHasher passwordHasher,
            PasswordResetDispatcher resetDispatcher)
        {
            _passwordRepository = passwordRepository;
            _passwordHasher = passwordHasher;
            _resetDispatcher = resetDispatcher;
        }

        public OperationResult RequestResetCode(string email, string cultureCode)
        {
            string normalizedEmail = AccountFieldValidator.NormalizeEmail(email);
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Password.EmailFormat
            };

            if (AccountFieldValidator.IsEmailValid(normalizedEmail))
            {
                result.ErrorKey = ErrorKeys.Password.DataModel;

                if (_resetDispatcher.SendResetCode(normalizedEmail, cultureCode))
                {
                    result.IsSuccess = true;
                    result.ErrorKey = string.Empty;
                }
            }

            return result;
        }

        public OperationResult VerifyResetCode(string email, string verificationCode)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Verification.IncorrectCode
            };

            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(verificationCode))
            {
                VerificationCodeValidationResult validationResult = _resetDispatcher.ValidateResetCode(
                    AccountFieldValidator.NormalizeEmail(email), verificationCode.Trim());
                result.ErrorKey = ErrorKeys.Password.DataModel;

                if (validationResult != null)
                {
                    result.IsSuccess = validationResult.Status == VerificationCodeStatus.Valid;
                    result.ErrorKey = VerificationCodeErrors.Resolve(
                        validationResult.Status, ErrorKeys.Password.DataModel);
                }
            }

            return result;
        }

        public OperationResult ResetPassword(PasswordReset resetPasswordRequest)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            if (resetPasswordRequest != null)
            {
                bool isPasswordValid = PasswordChangeValidator.TryValidateNewPassword(
                    resetPasswordRequest.NewPassword, out string validationErrorKey);

                if (isPasswordValid)
                {
                    result = ApplyReset(resetPasswordRequest);
                }
                else
                {
                    result.ErrorKey = validationErrorKey;
                }
            }

            return result;
        }

        private OperationResult ApplyReset(PasswordReset resetPasswordRequest)
        {
            OperationResult result = new OperationResult
            {
                IsSuccess = false,
                ErrorKey = ErrorKeys.Verification.ExpiredCode
            };

            if (!string.IsNullOrWhiteSpace(resetPasswordRequest.Email)
                && !string.IsNullOrWhiteSpace(resetPasswordRequest.VerificationCode))
            {
                string newHash = _passwordHasher.HashPassword(resetPasswordRequest.NewPassword);
                PasswordResetStatus resetStatus = _passwordRepository.ResetPasswordWithVerifiedCode(
                    AccountFieldValidator.NormalizeEmail(resetPasswordRequest.Email),
                    VerificationCodeStore.ComputeCodeHash(resetPasswordRequest.VerificationCode.Trim()),
                    newHash);
                result.IsSuccess = resetStatus == PasswordResetStatus.Reset;
                result.ErrorKey = ResolveResetErrorKey(resetStatus);
            }

            return result;
        }

        private static string ResolveResetErrorKey(PasswordResetStatus resetStatus)
        {
            string errorKey = ErrorKeys.Password.DataModel;

            if (resetStatus == PasswordResetStatus.Reset)
            {
                errorKey = string.Empty;
            }
            else if (resetStatus == PasswordResetStatus.NoVerifiedCode
                || resetStatus == PasswordResetStatus.UserNotFound)
            {
                errorKey = ErrorKeys.Verification.ExpiredCode;
            }
            else if (resetStatus != PasswordResetStatus.DataFailure)
            {
                _log.Warn("El restablecimiento de contraseña devolvió un estado desconocido.");
            }

            return errorKey;
        }
    }
}