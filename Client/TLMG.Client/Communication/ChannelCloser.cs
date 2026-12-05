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
                    CommunicationState state = client.State;
                    if (state == CommunicationState.Faulted)
                    {
                        Abort(client);
                    }
                    else if (state != CommunicationState.Closed)
                    {
                        client.Close();
                    }
                }
                catch (CommunicationException communicationException)
                {
                    _log.Warn("No se pudo cerrar el canal con el servidor.", communicationException);
                    Abort(client);
                }
                catch (TimeoutException timeoutException)
                {
                    _log.Warn("Se agotó el tiempo al cerrar el canal con el servidor.", timeoutException);
                    Abort(client);
                }
                catch (ObjectDisposedException disposedException)
                {
                    _log.Warn("El canal ya estaba liberado al cerrarlo.", disposedException);
                }
            }
        }

        internal static void Abort(ICommunicationObject client)
        {
            try
            {
                if (client != null && client.State != CommunicationState.Closed)
                {
                    client.Abort();
                }
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn("No se pudo abortar el canal con el servidor.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Warn("No se pudo abortar el canal con el servidor.", timeoutException);
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Warn("No se pudo abortar el canal con el servidor.", disposedException);
            }
        }
    }
}