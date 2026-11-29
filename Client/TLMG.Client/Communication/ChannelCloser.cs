using System;
using System.ServiceModel;

using log4net;

namespace TLMG.Client.Communication
{
    internal static class ChannelCloser
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(ChannelCloser));

        internal static void Close(ICommunicationObject client)
        {
            if (client != null)
            {
                try
                {
                    if (client.State == CommunicationState.Faulted)
                    {
                        client.Abort();
                    }
                    else
                    {
                        client.Close();
                    }
                }
                catch (CommunicationException communicationException)
                {
                    _log.Warn("No se pudo cerrar limpiamente un canal con el servidor.", communicationException);
                    client.Abort();
                }
                catch (TimeoutException timeoutException)
                {
                    _log.Warn("Se agotó el tiempo al cerrar un canal con el servidor.", timeoutException);
                    client.Abort();
                }
            }
        }
    }
}