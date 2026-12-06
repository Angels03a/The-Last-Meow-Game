using System.Windows;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal static class OperationResultNormalizer
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(OperationResultNormalizer));

        internal static TResult Normalize<TResult>(TResult result, string unexpectedErrorKey,
            string requestDescription = "procesar una respuesta")
            where TResult : OperationResult, new()
        {
            TResult normalizedResult = result;

            if (result == null)
            {
                _log.ErrorFormat("El servidor respondió sin resultado al {0}.", requestDescription);
                normalizedResult = CreateFailure<TResult>(unexpectedErrorKey);
            }
            else if (result.IsSuccess)
            {
                if (result.ErrorKey != string.Empty)
                {
                    _log.WarnFormat("El servidor devolvió una clave de error en una respuesta exitosa al {0}.",
                        requestDescription);
                    normalizedResult.ErrorKey = string.Empty;
                }
            }
            else if (!IsKnownErrorKey(result.ErrorKey))
            {
                _log.WarnFormat("El servidor devolvió una clave de error inválida al {0}.", requestDescription);
                normalizedResult.ErrorKey = unexpectedErrorKey;
            }

            return normalizedResult;
        }

        internal static TResult CreateFailure<TResult>(string errorKey)
            where TResult : OperationResult, new()
        {
            TResult failedResult = new TResult
            {
                IsSuccess = false,
                ErrorKey = errorKey
            };

            return failedResult;
        }

        private static bool IsKnownErrorKey(string errorKey)
        {
            bool isKnownErrorKey = CanLookUpResource(errorKey)
                && Application.Current.TryFindResource(errorKey) is string;

            return isKnownErrorKey;
        }

        private static bool CanLookUpResource(string errorKey)
        {
            return !string.IsNullOrWhiteSpace(errorKey) && Application.Current != null;
        }
    }
}
