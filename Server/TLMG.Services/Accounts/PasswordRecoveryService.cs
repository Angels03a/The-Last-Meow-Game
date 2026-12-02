using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Utilities;

namespace TLMG.Services.Accounts
{
    public class PasswordRecoveryService
    {
        private static readonly log4net.ILog _log = log4net.LogManager.GetLogger(typeof(PasswordRecoveryService));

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
            string errorKey = null;

            if (!AccountFieldValidator.IsEmailValid(normalizedEmail))
            {
                errorKey = ErrorKeys.Password.EmailFormat;
            }
            else if (!_resetDispatcher.SendResetCode(normalizedEmail, cultureCode))
            {
                errorKey = ErrorKeys.Password.DataModel;
            }

            OperationResult resetCodeRequestResult = CreateResult(errorKey);

            if (resetCodeRequestResult.IsSuccess)
            {
                resetCodeRequestResult.ErrorKey = string.Empty;
            }

            return resetCodeRequestResult;
        }

        public OperationResult VerifyResetCode(string email, string verificationCode)
        {
            string errorKey = ErrorKeys.Verification.IncorrectCode;
            bool isSuccess = false;

            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(verificationCode))
            {
                VerificationCodeValidationResult validationResult = _resetDispatcher.ValidateResetCode(
                    AccountFieldValidator.NormalizeEmail(email),
                    verificationCode.Trim());
                if (validationResult != null)
                {
                    errorKey = VerificationCodeErrors.Resolve(validationResult.Status, ErrorKeys.Password.DataModel);
                    isSuccess = validationResult.Status == VerificationCodeStatus.Valid;
                }
                else
                {
                    errorKey = ErrorKeys.Password.DataModel;
                }
            }

            return new OperationResult { IsSuccess = isSuccess, ErrorKey = errorKey };
        }

        public OperationResult ResetPassword(PasswordReset resetPasswordRequest)
        {
            string errorKey = ErrorKeys.Common.Unexpected;
            bool isSuccess = false;

            if (resetPasswordRequest != null)
            {
                errorKey = PasswordChangeValidator.ValidateNewPassword(resetPasswordRequest.NewPassword);

                if (errorKey == string.Empty)
                {
                    errorKey = ApplyReset(resetPasswordRequest, out isSuccess);
                }
            }

            return new OperationResult { IsSuccess = isSuccess, ErrorKey = errorKey };
        }

        private string ApplyReset(PasswordReset resetPasswordRequest, out bool isSuccess)
        {
            string errorKey = ErrorKeys.Verification.ExpiredCode;
            isSuccess = false;

            if (!string.IsNullOrWhiteSpace(resetPasswordRequest.Email)
                && !string.IsNullOrWhiteSpace(resetPasswordRequest.VerificationCode))
            {
                string newHash = _passwordHasher.HashPassword(resetPasswordRequest.NewPassword);
                PasswordResetStatus resetStatus = _passwordRepository.ResetPasswordWithVerifiedCode(
                    AccountFieldValidator.NormalizeEmail(resetPasswordRequest.Email),
                    VerificationCodeStore.ComputeCodeHash(resetPasswordRequest.VerificationCode.Trim()),
                    newHash);
                errorKey = ResolveResetErrorKey(resetStatus);
                isSuccess = resetStatus == PasswordResetStatus.Reset;
            }

            return errorKey;
        }

        private static string ResolveResetErrorKey(PasswordResetStatus resetStatus)
        {
            string errorKey;

            switch (resetStatus)
            {
                case PasswordResetStatus.Reset:
                    errorKey = string.Empty;
                    break;
                case PasswordResetStatus.NoVerifiedCode:
                case PasswordResetStatus.UserNotFound:
                    errorKey = ErrorKeys.Verification.ExpiredCode;
                    break;
                default:
                    if (resetStatus != PasswordResetStatus.DataFailure)
                    {
                        _log.Warn("El restablecimiento de contraseña devolvió un estado desconocido.");
                    }
                    errorKey = ErrorKeys.Password.DataModel;
                    break;
            }

            return errorKey;
        }

        private static OperationResult CreateResult(string errorKey)
        {
            OperationResult operationResult = new OperationResult
            {
                IsSuccess = errorKey == null,
                ErrorKey = errorKey
            };

            return operationResult;
        }
    }
}