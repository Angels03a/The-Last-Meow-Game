using System;
using System.ServiceModel;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class RequestSender
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(RequestSender));
        private readonly string _connectionErrorKey;
        private readonly string _unexpectedErrorKey;

        internal RequestSender(string connectionErrorKey, string unexpectedErrorKey)
        {
            _connectionErrorKey = connectionErrorKey;
            _unexpectedErrorKey = unexpectedErrorKey;
        }

        internal ResultType Send<ClientType, ResultType>(
            Func<ClientType, ResultType> sendRequest, string requestDescription)
            where ClientType : class, ICommunicationObject, new()
            where ResultType : OperationResult, new()
        {
            ClientType client = null;
            ResultType requestResult;

            try
            {
                client = new ClientType();
                requestResult = sendRequest(client);
            }
            catch (FaultException<SystemFault> systemFault)
            {
                _log.Error(
                    string.Format(
                        "El servidor reportó un error de infraestructura al {0}: {1}",
                        requestDescription, systemFault.Detail?.SystemErrorMessage),
                    systemFault);
                requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_unexpectedErrorKey);
            }
            catch (FaultException faultException)
            {
                _log.Error(
                    string.Format("El servidor devolvió una falla inesperada al {0}.", requestDescription),
                    faultException);
                requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_unexpectedErrorKey);
            }
            catch (CommunicationException communicationException)
            {
                _log.Error(string.Format("Error de comunicación al {0}.", requestDescription),
                    communicationException);
                requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_connectionErrorKey);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error(string.Format("Se agotó el tiempo al {0}.", requestDescription), timeoutException);
                requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_connectionErrorKey);
            }
            finally
            {
                ChannelCloser.Close(client);
            }

            requestResult = OperationResultNormalizer.Normalize(requestResult, _unexpectedErrorKey,
                requestDescription);

            return requestResult;
        }
    }
}