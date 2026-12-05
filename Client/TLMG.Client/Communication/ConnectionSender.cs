using System;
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

            if (sendOperation != null && onFailure != null)
            {
                bool hasTransportFailure = false;
                try
                {
                    sendOperation();
                    wasSent = true;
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

                if (hasTransportFailure)
                {
                    onFailure();
                }
            }

            return wasSent;
        }
    }
}