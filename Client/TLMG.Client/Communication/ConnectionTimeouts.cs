using System;
using System.Diagnostics;
using System.ServiceModel;

using log4net;

namespace TLMG.Client.Communication
{
    internal static class ConnectionTimeouts
    {
        private static readonly TimeSpan _openTimeout = TimeSpan.FromMilliseconds(650);
        private static readonly TimeSpan _requestTimeout = TimeSpan.FromMilliseconds(500);
        private static readonly ILog _log = LogManager.GetLogger(typeof(ConnectionTimeouts));

        internal static void Open(ICommunicationObject client)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            client.Open(_openTimeout);
            _log.DebugFormat("Apertura de canal WCF: {0:F2} ms.", elapsed.Elapsed.TotalMilliseconds);
        }

        internal static void BeginOpen(ICommunicationObject client, AsyncCallback onOpened)
        {
            client.BeginOpen(_openTimeout, onOpened, null);
            _log.Debug("Apertura no bloqueante de canal WCF iniciada.");
        }

        internal static bool Send(IClientChannel channel, Action send)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            bool wasExecuted = Send(channel, send, _requestTimeout);

            if (wasExecuted)
            {
                _log.DebugFormat("Envío WCF: {0:F2} ms.", elapsed.Elapsed.TotalMilliseconds);
            }

            return wasExecuted;
        }

        internal static bool Send(IClientChannel channel, Action send, TimeSpan timeout)
        {
            bool wasExecuted = false;

            if (HasExecutableOperation(channel, send) && timeout > TimeSpan.Zero)
            {
                TimeSpan originalTimeout = channel.OperationTimeout;
                try
                {
                    channel.OperationTimeout = timeout;
                    send();
                    wasExecuted = true;
                }
                finally
                {
                    RestoreIfOpened(channel, originalTimeout);
                }
            }

            return wasExecuted;
        }

        private static void RestoreIfOpened(IClientChannel channel, TimeSpan originalTimeout)
        {
            try
            {
                if (channel.State == CommunicationState.Opened)
                {
                    channel.OperationTimeout = originalTimeout;
                }
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn("No se pudo restaurar el tiempo de espera del canal.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Warn("No se pudo restaurar el tiempo de espera del canal.", timeoutException);
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Warn("No se pudo restaurar el tiempo de espera del canal.", disposedException);
            }
        }

        private static bool HasExecutableOperation(IClientChannel channel, Action send)
        {
            return channel != null && send != null;
        }
    }
}