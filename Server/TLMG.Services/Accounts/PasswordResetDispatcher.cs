using log4net;

using TLMG.Domain.Repositories;
using TLMG.Services.Utilities;

namespace TLMG.Services.Accounts
{
    public class PasswordResetDispatcher
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PasswordResetDispatcher));

        private readonly VerificationCodeStore _verificationCodeStore;
        private readonly EmailUtility _emailUtility;
        private readonly IPlayerRepository _playerRepository;
        private readonly VerificationCodeGenerator _codeGeneratorUtility;

        public PasswordResetDispatcher(
            VerificationCodeStore verificationCodeStore,
            EmailUtility emailUtility,
            IPlayerRepository playerRepository)
        {
            _verificationCodeStore = verificationCodeStore;
            _emailUtility = emailUtility;
            _playerRepository = playerRepository;
            _codeGeneratorUtility = new VerificationCodeGenerator();
        }

        public bool SendResetCode(string normalizedEmail, string cultureCode)
        {
            bool wasHandled = false;
            PlayerCredentials credentials = _playerRepository.FindCredentialsByEmail(normalizedEmail);

            if (credentials == null)
            {
                _log.Warn("La consulta de recuperación no devolvió credenciales.");
            }
            else if (credentials.Status == CredentialsLookupStatus.Found)
            {
                wasHandled = SendCodeToUser(credentials.UserId, normalizedEmail, cultureCode);
            }
            else if (credentials.Status == CredentialsLookupStatus.NotFound)
            {
                wasHandled = true;
            }
            else if (credentials.Status != CredentialsLookupStatus.DataFailure)
            {
                _log.Warn("La consulta de recuperación devolvió un estado desconocido.");
            }

            return wasHandled;
        }

        public VerificationCodeValidationResult ValidateResetCode(string normalizedEmail, string plainCode)
        {
            VerificationCodeValidationResult validationResult = new VerificationCodeValidationResult
            {
                Status = VerificationCodeStatus.NoActiveCode
            };
            PlayerCredentials credentials = _playerRepository.FindCredentialsByEmail(normalizedEmail);

            if (credentials == null)
            {
                _log.Warn("La consulta de verificación no devolvió credenciales.");
                validationResult.Status = VerificationCodeStatus.UnexpectedError;
            }
            else if (credentials.Status == CredentialsLookupStatus.Found)
            {
                validationResult = _verificationCodeStore.ValidatePasswordResetCode(credentials.UserId, plainCode);
            }
            else if (credentials.Status == CredentialsLookupStatus.DataFailure)
            {
                validationResult.Status = VerificationCodeStatus.UnexpectedError;
            }

            return validationResult;
        }

        private bool SendCodeToUser(int userId, string normalizedEmail, string cultureCode)
        {
            bool wasDispatched = false;
            string plainCode = _codeGeneratorUtility.GenerateSixDigitCode();

            bool wasCodeSaved = _verificationCodeStore.SavePasswordResetCode(userId, plainCode);

            if (wasCodeSaved && _emailUtility == null)
            {
                _log.ErrorFormat("No hay servicio de correo para enviar el código del jugador {0}.", userId);
            }
            else if (wasCodeSaved)
            {
                string subject = EmailTemplates.GetPasswordResetSubject(cultureCode);
                string body = EmailTemplates.GetPasswordResetBody(plainCode, cultureCode);
                wasDispatched = _emailUtility.SendEmail(normalizedEmail, subject, body);
                _log.InfoFormat("Código de recuperación enviado al jugador {0}: {1}.", userId, wasDispatched);
            }

            return wasDispatched;
        }
    }
}
