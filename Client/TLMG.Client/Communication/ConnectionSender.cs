using System;
using System.Configuration;
using System.ServiceModel;

using log4net;

namespace TLMG.Client.Communication
{
    internal static class ConnectionSender
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(ConnectionSender));

        internal static bool TrySend(Action sendOperation, string operationDescription, Action onFailure)
        {
            bool wasSent = false;

            if (sendOperation != null)
            {
                bool ExecuteOperation()
                {
                    sendOperation();
                    return true;
                }

                wasSent = TrySendWithResult(ExecuteOperation, operationDescription, onFailure);
            }

            return wasSent;
        }

        internal static bool TrySendWithResult(Func<bool> sendOperation, string operationDescription,
            Action onFailure)
        {
            bool wasSent = false;

            if (sendOperation != null && onFailure != null)
            {
                wasSent = Run(sendOperation, operationDescription, out bool hasTransportFailure);
                if (hasTransportFailure)
                {
                    onFailure();
                }
            }

            return wasSent;
        }

        private static bool Run(Func<bool> sendOperation, string operationDescription,
            out bool hasTransportFailure)
        {
            bool wasSent = false;
            hasTransportFailure = false;

            try
            {
                wasSent = sendOperation();
            }
            catch (FaultException faultException)
            {
                _log.Error(string.Format("El servidor rechazó la solicitud al {0}.", operationDescription),
                    faultException);
            }
            catch (CommunicationException communicationException)
            {
                _log.Error(string.Format("Error de comunicación al {0}.", operationDescription),
                    communicationException);
                hasTransportFailure = true;
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error(string.Format("Se agotó el tiempo al {0}.", operationDescription), timeoutException);
                hasTransportFailure = true;
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Error(string.Format("El canal fue liberado al {0}.", operationDescription), disposedException);
                hasTransportFailure = true;
            }
            catch (ConfigurationErrorsException configurationException)
            {
                _log.Error(string.Format("Error de configuración del cliente WCF al {0}; la solicitud se trata "
                    + "como no enviada.", operationDescription), configurationException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(string.Format("El cliente WCF rechazó la operación al {0}; la solicitud se trata "
                    + "como no enviada.", operationDescription), invalidOperationException);
            }

            return wasSent;
        }
    }
}