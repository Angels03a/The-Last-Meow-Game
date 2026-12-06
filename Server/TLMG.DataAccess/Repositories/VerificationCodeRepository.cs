using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

using log4net;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Domain.Repositories;

namespace TLMG.DataAccess.Repositories
{
    public class VerificationCodeRepository : IVerificationCodeRepository
    {
        private const int EmailLength = 254;
        private const int NicknameLength = 12;
        private const int HashLength = 255;
        private const int CodeTypeLength = 30;
        private const int NoFailedAttempts = 0;
        private const int NoPendingId = 0;
        private const string SavedStatus = "Saved";
        private const string CreatedStatus = "Created";

        private static readonly ILog _log = LogManager.GetLogger(typeof(VerificationCodeRepository));

        public bool SavePendingRegistration(PendingRegistrationRecord pendingRegistration)
        {
            bool wasSaved = false;
            const string StoredProcedureCommand =
                "EXEC dbo.SavePendingRegistration @email, @nickname, @password_hash, @created_at_utc, @expires_at_utc";

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    SqlParameter emailParameter =
                        VerificationCodeParameters.CreateVarCharParameter(
                            "@email", pendingRegistration.Email, EmailLength);
                    SqlParameter nicknameParameter =
                        VerificationCodeParameters.CreateVarCharParameter(
                            "@nickname", pendingRegistration.Nickname, NicknameLength);
                    SqlParameter passwordHashParameter =
                        VerificationCodeParameters.CreateVarCharParameter(
                            "@password_hash", pendingRegistration.PasswordHash, HashLength);
                    SqlParameter createdAtParameter =
                        VerificationCodeParameters.CreateDateTimeParameter(
                            "@created_at_utc", pendingRegistration.CreatedAtUtc);
                    SqlParameter expiresAtParameter =
                        VerificationCodeParameters.CreateDateTimeParameter(
                            "@expires_at_utc", pendingRegistration.ExpiresAtUtc);

                    SavePendingRegistrationResult savePendingRegistrationResult = context.Database
                        .SqlQuery<SavePendingRegistrationResult>(
                            StoredProcedureCommand,
                            emailParameter,
                            nicknameParameter,
                            passwordHashParameter,
                            createdAtParameter,
                            expiresAtParameter)
                        .FirstOrDefault();

                    wasSaved = ConfirmPendingRegistration(pendingRegistration, savePendingRegistrationResult);
                }
            }
            catch (SqlException sqlException)
            {
                LogPendingFailure("Error SQL al guardar el registro pendiente.", sqlException);
            }
            catch (DataException dataException)
            {
                LogPendingFailure("La base de datos falló al guardar el registro pendiente.", dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    "No se pudo leer el resultado del registro pendiente; la escritura no está confirmada.",
                    invalidOperationException);
            }

            return wasSaved;
        }

        public PlayerExistenceLookupStatus FindPendingRegistrationByEmail(
            string email, out PendingRegistrationRecord pendingRecord)
        {
            pendingRecord = null;
            PlayerExistenceLookupStatus pendingRegistrationLookupStatus = PlayerExistenceLookupStatus.DataFailure;
            const string StoredProcedureCommand = "EXEC dbo.FindPendingRegistration @email";

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    SqlParameter emailParameter =
                        VerificationCodeParameters.CreateVarCharParameter("@email", email, EmailLength);

                    pendingRecord = context.Database
                        .SqlQuery<PendingRegistrationRecord>(StoredProcedureCommand, emailParameter)
                        .FirstOrDefault();
                    pendingRegistrationLookupStatus = PlayerExistenceLookupStatus.NotFound;

                    if (pendingRecord != null)
                    {
                        pendingRegistrationLookupStatus = PlayerExistenceLookupStatus.Exists;
                    }
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Error SQL al consultar el registro pendiente.", sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error("La base de datos falló al consultar el registro pendiente.", dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error("Entity Framework no pudo leer el registro pendiente.", invalidOperationException);
            }

            return pendingRegistrationLookupStatus;
        }

        public void DeletePendingRegistration(int pendingId)
        {
            const string StoredProcedureCommand = "EXEC dbo.DeletePendingRegistration @id_pending";

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    SqlParameter pendingIdParameter =
                        new SqlParameter("@id_pending", SqlDbType.Int) { Value = pendingId };

                    context.Database.ExecuteSqlCommand(StoredProcedureCommand, pendingIdParameter);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Error SQL al eliminar el registro pendiente.", sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error("La base de datos falló al eliminar el registro pendiente.", dataException);
            }
        }

        public bool SaveCode(VerificationCodeRecord verificationCodeRecord)
        {
            bool wasCodeSaved = false;
            const string StoredProcedureCommand =
                "EXEC dbo.CreateVerificationCode @id_user, @id_pending, @type, @code_hash, @expiration_utc";

            string codeTypeText = ConvertToCodeTypeText(verificationCodeRecord.Type);

            if (codeTypeText != null)
            {
                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    {
                        SqlParameter userIdParameter =
                            VerificationCodeParameters.CreateNullableIntParameter(
                                "@id_user", verificationCodeRecord.UserId);
                        SqlParameter pendingIdParameter =
                            VerificationCodeParameters.CreateNullableIntParameter(
                                "@id_pending", verificationCodeRecord.PendingId);
                        SqlParameter typeParameter =
                            VerificationCodeParameters.CreateVarCharParameter("@type", codeTypeText, CodeTypeLength);
                        SqlParameter codeHashParameter =
                            VerificationCodeParameters.CreateVarCharParameter(
                                "@code_hash", verificationCodeRecord.CodeHash, HashLength);
                        SqlParameter expirationParameter =
                            VerificationCodeParameters.CreateDateTimeParameter(
                                "@expiration_utc", verificationCodeRecord.ExpiresAtUtc);

                        CreateVerificationCodeResult createVerificationCodeResult = context.Database
                            .SqlQuery<CreateVerificationCodeResult>(
                                StoredProcedureCommand,
                                userIdParameter,
                                pendingIdParameter,
                                typeParameter,
                                codeHashParameter,
                                expirationParameter)
                            .FirstOrDefault();

                        wasCodeSaved = createVerificationCodeResult != null
                            && createVerificationCodeResult.status == CreatedStatus;
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error("Error SQL al ejecutar dbo.CreateVerificationCode.", sqlException);
                }
                catch (DataException dataException)
                {
                    _log.Error("La base de datos falló al ejecutar dbo.CreateVerificationCode.", dataException);
                }
                catch (InvalidOperationException invalidOperationException)
                {
                    _log.Error(
                        "No se pudo leer el resultado de dbo.CreateVerificationCode; la escritura no está confirmada.",
                        invalidOperationException);
                }
            }

            return wasCodeSaved;
        }

        public VerificationCodeValidationResult ValidateCode(
            VerificationCodeRecord verificationCode,
            DateTime nowUtc)
        {
            VerificationCodeValidationResult verificationCodeValidationResult =
                new VerificationCodeValidationResult
                {
                    Status = VerificationCodeStatus.UnexpectedError,
                    AttemptsFailed = NoFailedAttempts
                };

            const string StoredProcedureCommand =
                "EXEC dbo.ValidateVerificationCode @id_user, @id_pending, @type, @code_hash, @now_utc";

            string codeTypeText = ConvertToCodeTypeText(verificationCode.Type);

            if (codeTypeText != null)
            {
                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    {
                        SqlParameter userIdParameter =
                            VerificationCodeParameters.CreateNullableIntParameter("@id_user", verificationCode.UserId);
                        SqlParameter pendingIdParameter =
                            VerificationCodeParameters.CreateNullableIntParameter(
                                "@id_pending", verificationCode.PendingId);
                        SqlParameter typeParameter =
                            VerificationCodeParameters.CreateVarCharParameter("@type", codeTypeText, CodeTypeLength);
                        SqlParameter codeHashParameter =
                            VerificationCodeParameters.CreateVarCharParameter(
                                "@code_hash", verificationCode.CodeHash, HashLength);
                        SqlParameter nowUtcParameter =
                            VerificationCodeParameters.CreateDateTimeParameter("@now_utc", nowUtc);

                        ValidateVerificationCodeResult validateVerificationCodeResult = context.Database
                            .SqlQuery<ValidateVerificationCodeResult>(
                                StoredProcedureCommand,
                                userIdParameter,
                                pendingIdParameter,
                                typeParameter,
                                codeHashParameter,
                                nowUtcParameter)
                            .FirstOrDefault();

                        if (validateVerificationCodeResult != null)
                        {
                            verificationCodeValidationResult.Status =
                                ConvertToStatus(validateVerificationCodeResult.status);
                            verificationCodeValidationResult.AttemptsFailed =
                                validateVerificationCodeResult.attempts_failed ?? NoFailedAttempts;
                        }
                        else
                        {
                            _log.Error("dbo.ValidateVerificationCode no devolvió ninguna fila.");
                        }
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error("Error SQL al ejecutar dbo.ValidateVerificationCode.", sqlException);
                }
                catch (DataException dataException)
                {
                    _log.Error("La base de datos falló al ejecutar dbo.ValidateVerificationCode.", dataException);
                }
                catch (InvalidOperationException invalidOperationException)
                {
                    _log.Error(
                        "No se pudo leer el resultado de dbo.ValidateVerificationCode; "
                        + "la escritura no está confirmada.",
                        invalidOperationException);
                }
            }

            return verificationCodeValidationResult;
        }

        private static VerificationCodeStatus ConvertToStatus(string storedProcedureStatus)
        {
            const string ValidStatus = "Valid";
            const string InvalidStatus = "Invalid";
            const string TooManyAttemptsStatus = "TooManyAttempts";
            const string ExpiredStatus = "Expired";
            const string NoActiveCodeStatus = "NoActiveCode";

            VerificationCodeStatus verificationCodeStatus = VerificationCodeStatus.UnexpectedError;

            if (storedProcedureStatus == ValidStatus)
            {
                verificationCodeStatus = VerificationCodeStatus.Valid;
            }
            else if (storedProcedureStatus == InvalidStatus)
            {
                verificationCodeStatus = VerificationCodeStatus.Invalid;
            }
            else if (storedProcedureStatus == TooManyAttemptsStatus)
            {
                verificationCodeStatus = VerificationCodeStatus.TooManyAttempts;
            }
            else if (storedProcedureStatus == ExpiredStatus)
            {
                verificationCodeStatus = VerificationCodeStatus.Expired;
            }
            else if (storedProcedureStatus == NoActiveCodeStatus)
            {
                verificationCodeStatus = VerificationCodeStatus.NoActiveCode;
            }

            return verificationCodeStatus;
        }

        private static string ConvertToCodeTypeText(VerificationCodeType verificationCodeType)
        {
            const string RegistrationText = "CODE_REGISTRATION";
            const string LogInText = "CODE_LOGIN";
            const string PasswordChangeText = "CODE_PASSWORD_CHANGE";
            const string PasswordResetText = "CODE_PASSWORD_RESET";

            string codeTypeText = null;

            if (verificationCodeType == VerificationCodeType.Registration)
            {
                codeTypeText = RegistrationText;
            }
            else if (verificationCodeType == VerificationCodeType.LogIn)
            {
                codeTypeText = LogInText;
            }
            else if (verificationCodeType == VerificationCodeType.PasswordChange)
            {
                codeTypeText = PasswordChangeText;
            }
            else if (verificationCodeType == VerificationCodeType.PasswordReset)
            {
                codeTypeText = PasswordResetText;
            }
            else
            {
                _log.ErrorFormat("Tipo de código de verificación no soportado: {0}.", verificationCodeType);
            }

            return codeTypeText;
        }

        private static void LogPendingFailure(string failureDescription, Exception failure)
        {
            if (SqlErrorInspector.TryFindUniquenessErrorNumber(failure, out int errorNumber))
            {
                _log.WarnFormat("Una restricción de unicidad rechazó el registro pendiente: {0}",
                    SqlErrorInspector.DescribeUniquenessViolation(failure, errorNumber));
            }
            else
            {
                _log.Error(failureDescription, failure);
            }
        }

        private static bool ConfirmPendingRegistration(
            PendingRegistrationRecord pendingRegistration, SavePendingRegistrationResult storedResult)
        {
            bool wasConfirmed = IsConfirmedPendingSave(storedResult);

            if (wasConfirmed)
            {
                pendingRegistration.PendingId = storedResult.PendingId.Value;
            }
            else
            {
                string failedStatus = storedResult?.Status;

                _log.WarnFormat("dbo.SavePendingRegistration no guardó el registro. Estado: {0}.", failedStatus);
            }

            return wasConfirmed;
        }

        private static bool IsConfirmedPendingSave(SavePendingRegistrationResult storedResult)
        {
            bool isConfirmed = false;

            if (storedResult != null)
            {
                isConfirmed = storedResult.Status == SavedStatus
                    && storedResult.PendingId.GetValueOrDefault() > NoPendingId;
            }

            return isConfirmed;
        }

        private class SavePendingRegistrationResult
        {
            public string Status { get; set; }
            public int? PendingId { get; set; }
        }

        private class CreateVerificationCodeResult
        {
            public string status { get; set; }
            public int? id_code { get; set; }
        }

        private class ValidateVerificationCodeResult
        {
            public string status { get; set; }
            public int? attempts_failed { get; set; }
        }

        private static class VerificationCodeParameters
        {
            internal static SqlParameter CreateVarCharParameter(string parameterName, string value, int length)
            {
                SqlParameter sqlParameter = new SqlParameter(parameterName, SqlDbType.VarChar, length)
                {
                    Value = (object)value ?? DBNull.Value
                };

                return sqlParameter;
            }

            internal static SqlParameter CreateDateTimeParameter(string parameterName, DateTime value)
            {
                SqlParameter sqlParameter = new SqlParameter(parameterName, SqlDbType.DateTime2)
                {
                    Value = value
                };

                return sqlParameter;
            }

            internal static SqlParameter CreateNullableIntParameter(string parameterName, int? value)
            {
                SqlParameter sqlParameter = new SqlParameter(parameterName, SqlDbType.Int)
                {
                    Value = (object)value ?? DBNull.Value
                };

                return sqlParameter;
            }
        }
    }
}