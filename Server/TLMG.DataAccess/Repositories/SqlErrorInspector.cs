using System;
using System.Data.SqlClient;

namespace TLMG.DataAccess.Repositories
{
    internal static class SqlErrorInspector
    {
        private const int UniqueIndexViolationNumber = 2601;
        private const int UniqueConstraintViolationNumber = 2627;
        private const int NoErrorNumber = 0;
        private const string UniquenessDiagnosticFormat = "error SQL {0}, tipo {1}.{2}{3}";

        internal static bool TryFindUniquenessErrorNumber(Exception exception, out int errorNumber)
        {
            Exception currentException = exception;
            SqlException sqlException = null;
            errorNumber = NoErrorNumber;

            while (currentException != null && sqlException == null)
            {
                sqlException = currentException as SqlException;
                currentException = currentException.InnerException;
            }

            bool isUniquenessViolation = sqlException != null && IsUniquenessNumber(sqlException.Number);

            if (isUniquenessViolation)
            {
                errorNumber = sqlException.Number;
            }

            return isUniquenessViolation;
        }

        internal static string DescribeUniquenessViolation(Exception exception, int errorNumber)
        {
            string description = string.Format(UniquenessDiagnosticFormat, errorNumber,
                exception.GetType().FullName, Environment.NewLine, exception.StackTrace);

            return description;
        }

        private static bool IsUniquenessNumber(int errorNumber)
        {
            return errorNumber == UniqueIndexViolationNumber || errorNumber == UniqueConstraintViolationNumber;
        }
    }
}