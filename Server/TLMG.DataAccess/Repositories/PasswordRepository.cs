using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

using log4net;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Domain.Repositories;

namespace TLMG.DataAccess.Repositories
{
    public class PasswordRepository : IPasswordRepository
    {
        private const int EmailLength = 254;
        private const int HashLength = 255;
        private const string ChangedStatus = "Changed";
        private const string StaleCredentialsStatus = "StaleCredentials";
        private const string ResetStatus = "Reset";
        private const string NoVerifiedCodeStatus = "NoVerifiedCode";
        private const string UserNotFoundStatus = "UserNotFound";

        private static readonly ILog _log = LogManager.GetLogger(typeof(PasswordRepository));

        public PasswordHashLookup FindPasswordHashByUserId(int userId)
        {
            PasswordHashLookup hashLookup = new PasswordHashLookup { Status = CredentialsLookupStatus.NotFound };

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    string storedHash = (from user in context.User.AsNoTracking()
                                         where user.id_user == userId
                                         select user.password_hash).FirstOrDefault();

                    if (storedHash != null)
                    {
                        hashLookup.Status = CredentialsLookupStatus.Found;
                        hashLookup.PasswordHash = storedHash;
                    }
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(
                    string.Format("Error de conexión al leer la contraseña del jugador {0}.", userId),
                    sqlException);
                hashLookup.Status = CredentialsLookupStatus.DataFailure;
            }
            catch (DataException dataException)
            {
                _log.Error(
                    string.Format("La base de datos falló al leer la contraseña del jugador {0}.", userId),
                    dataException);
                hashLookup.Status = CredentialsLookupStatus.DataFailure;
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo leer la contraseña del jugador {0}.", userId),
                    invalidOperationException);
                hashLookup.Status = CredentialsLookupStatus.DataFailure;
            }

            return hashLookup;
        }

        public PasswordChangeStatus ChangePassword(int userId, string currentHash, string newHash)
        {
            PasswordChangeStatus changeStatus = PasswordChangeStatus.DataFailure;
            const string Command = "EXEC dbo.ChangePassword @id_user, @current_hash, @new_hash, @now_utc";

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    PasswordWriteResult changePasswordResult = context.Database
                        .SqlQuery<PasswordWriteResult>(
                            Command,
                            new SqlParameter("@id_user", SqlDbType.Int) { Value = userId },
                            CreateHashParameter("@current_hash", currentHash),
                            CreateHashParameter("@new_hash", newHash),
                            CreateNowParameter())
                        .FirstOrDefault();

                    changeStatus = ConvertChangeStatus(changePasswordResult);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(
                    string.Format("Error SQL al cambiar la contraseña del jugador {0}.", userId),
                    sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error(
                    string.Format("La base de datos falló al cambiar la contraseña del jugador {0}.", userId),
                    dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("No se pudo leer el resultado del cambio de contraseña del jugador {0}; "
                        + "la escritura no está confirmada.",
                        userId),
                    invalidOperationException);
            }

            return changeStatus;
        }

        public PasswordResetStatus ResetPasswordWithVerifiedCode(
            string email,
            string codeHash,
            string newPasswordHash)
        {
            PasswordResetStatus resetStatus = PasswordResetStatus.DataFailure;
            const string Command =
                "EXEC dbo.ResetPasswordWithVerifiedCode @email, @code_hash, @new_password_hash, @now_utc";

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    PasswordWriteResult resetPasswordResult = context.Database
                        .SqlQuery<PasswordWriteResult>(
                            Command,
                            new SqlParameter("@email", SqlDbType.VarChar, EmailLength) { Value = email },
                            CreateHashParameter("@code_hash", codeHash),
                            CreateHashParameter("@new_password_hash", newPasswordHash),
                            CreateNowParameter())
                        .FirstOrDefault();

                    resetStatus = ConvertResetStatus(resetPasswordResult);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Error SQL al restablecer una contraseña con código.", sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error("La base de datos falló al restablecer una contraseña con código.", dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    "No se pudo leer el resultado del restablecimiento de contraseña; la escritura no está confirmada.",
                    invalidOperationException);
            }

            return resetStatus;
        }

        private static PasswordChangeStatus ConvertChangeStatus(PasswordWriteResult changePasswordResult)
        {
            PasswordChangeStatus changeStatus = PasswordChangeStatus.DataFailure;

            if (changePasswordResult != null)
            {
                if (changePasswordResult.status == ChangedStatus)
                {
                    changeStatus = PasswordChangeStatus.Changed;
                }
                else if (changePasswordResult.status == StaleCredentialsStatus)
                {
                    changeStatus = PasswordChangeStatus.StaleCredentials;
                }
                else if (changePasswordResult.status == UserNotFoundStatus)
                {
                    changeStatus = PasswordChangeStatus.UserNotFound;
                }
                else
                {
                    _log.ErrorFormat(
                        "dbo.ChangePassword devolvió un estado desconocido: {0}.", changePasswordResult.status);
                }
            }

            return changeStatus;
        }

        private static PasswordResetStatus ConvertResetStatus(PasswordWriteResult resetPasswordResult)
        {
            PasswordResetStatus resetStatus = PasswordResetStatus.DataFailure;

            if (resetPasswordResult != null)
            {
                if (resetPasswordResult.status == ResetStatus)
                {
                    resetStatus = PasswordResetStatus.Reset;
                }
                else if (resetPasswordResult.status == NoVerifiedCodeStatus)
                {
                    resetStatus = PasswordResetStatus.NoVerifiedCode;
                }
                else if (resetPasswordResult.status == UserNotFoundStatus)
                {
                    resetStatus = PasswordResetStatus.UserNotFound;
                }
                else
                {
                    _log.ErrorFormat(
                        "dbo.ResetPasswordWithVerifiedCode devolvió un estado desconocido: {0}.",
                        resetPasswordResult.status);
                }
            }

            return resetStatus;
        }

        private static SqlParameter CreateHashParameter(string parameterName, string value)
        {
            SqlParameter hashParameter = new SqlParameter(parameterName, SqlDbType.VarChar, HashLength)
            {
                Value = value
            };

            return hashParameter;
        }

        private static SqlParameter CreateNowParameter()
        {
            SqlParameter nowParameter = new SqlParameter("@now_utc", SqlDbType.DateTime2)
            {
                Value = DateTime.UtcNow
            };

            return nowParameter;
        }

        private class PasswordWriteResult
        {
            public string status { get; set; }
        }
    }
}