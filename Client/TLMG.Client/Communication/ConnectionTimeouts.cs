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

        internal static void Send(IClientChannel channel, Action send)
        {
            TimeSpan originalTimeout = channel.OperationTimeout;
            Stopwatch elapsed = Stopwatch.StartNew();
            channel.OperationTimeout = _requestTimeout;
            send();
            RestoreIfOpened(channel, originalTimeout);
            _log.DebugFormat(
                "Solicitud WCF de vinculación o contexto: {0:F2} ms.",
                elapsed.Elapsed.TotalMilliseconds);
        }

        internal static void RestoreIfOpened(IClientChannel channel, TimeSpan originalTimeout)
        {
            if (channel.State == CommunicationState.Opened)
            {
                channel.OperationTimeout = originalTimeout;
            }
        }
    }
}