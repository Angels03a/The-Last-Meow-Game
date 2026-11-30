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

            try
            {
                sendOperation();
                wasSent = true;
            }
            catch (CommunicationException communicationException)
            {
                _log.Error(string.Format("Error de comunicación al {0}.", operationDescription),
                    communicationException);
                onFailure();
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error(string.Format("Se agotó el tiempo al {0}.", operationDescription), timeoutException);
                onFailure();
            }

            return wasSent;
        }
    }
}