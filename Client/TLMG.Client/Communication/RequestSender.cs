using System;
using System.Configuration;
using System.Reflection;
using System.Runtime.ExceptionServices;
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

        private readonly Action _notifyTransportFailure;

        internal RequestSender(string connectionErrorKey, string unexpectedErrorKey,
            Action notifyTransportFailure = null)
        {
            _connectionErrorKey = connectionErrorKey;
            _unexpectedErrorKey = unexpectedErrorKey;
            _notifyTransportFailure = notifyTransportFailure;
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
                if (sendRequest != null && TryCreateClient(out client))
                {
                    requestResult = sendRequest(client);
                }
                else
                {
                    requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_unexpectedErrorKey);
                }
            }
            catch (FaultException<SystemFault> systemFault)
            {
                _log.Error(
                    string.Format("El servidor reportó un error de infraestructura al {0}.", requestDescription),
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
                requestResult = TransportFailure<ResultType>(requestDescription, communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                requestResult = TransportFailure<ResultType>(requestDescription, timeoutException);
            }
            catch (ObjectDisposedException disposedException)
            {
                requestResult = TransportFailure<ResultType>(requestDescription, disposedException);
            }
            catch (ConfigurationErrorsException configurationException)
            {
                _log.Error("No se pudo configurar el cliente WCF.", configurationException);
                requestResult = OperationResultNormalizer.CreateFailure<ResultType>(_unexpectedErrorKey);
            }
            finally
            {
                ChannelCloser.Close(client);
            }

            requestResult = OperationResultNormalizer.Normalize(requestResult, _unexpectedErrorKey,
                requestDescription);

            return requestResult;
        }

        private static bool TryCreateClient<ClientType>(out ClientType client)
            where ClientType : class, ICommunicationObject, new()
        {
            bool wasCreated = false;
            client = null;
            try
            {
                client = new ClientType();
                wasCreated = true;
            }
            catch (TargetInvocationException constructionException)
            {
                Exception cause = constructionException.InnerException;
                bool isConfigurationFailure = cause is ConfigurationErrorsException || IsClientLifecycleFailure(cause);
                if (isConfigurationFailure)
                {
                    _log.Error("La configuración impidió crear el cliente WCF.", constructionException);
                }
                else
                {
                    ExceptionDispatchInfo.Capture(cause ?? constructionException).Throw();
                }
            }

            return wasCreated;
        }

        private ResultType TransportFailure<ResultType>(string requestDescription, Exception exception)
            where ResultType : OperationResult, new()
        {
            _log.Error(string.Format("Falló el transporte al {0}.", requestDescription), exception);
            _notifyTransportFailure?.Invoke();
            return OperationResultNormalizer.CreateFailure<ResultType>(_connectionErrorKey);
        }

        private static bool IsClientLifecycleFailure(Exception cause)
        {
            bool isDisposedFailure = cause is ObjectDisposedException;

            return cause is InvalidOperationException && !isDisposedFailure;
        }
    }
}