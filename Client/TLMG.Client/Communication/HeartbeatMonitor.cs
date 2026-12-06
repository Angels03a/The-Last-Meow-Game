using System;
using System.Diagnostics;
using System.ServiceModel;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class HeartbeatMonitor
    {
        internal const int IntervalMilliseconds = 3000;
        private const int HeartbeatSilenceMilliseconds = 9000;
        private const int HeartbeatSendSpacingDivisor = 6;
        internal const int SendSpacingMilliseconds = IntervalMilliseconds / HeartbeatSendSpacingDivisor;
        private const int NoHeartbeatSequence = 0;
        private static readonly TimeSpan _heartbeatOperationTimeout = TimeSpan.FromMilliseconds(250);
        private static readonly ILog _log = LogManager.GetLogger(typeof(HeartbeatMonitor));

        private readonly IRegisteredSessionContext _session;
        private readonly Stopwatch _clock;
        private readonly Func<IHeartbeatCallback, bool> _isKnownCallback;
        private readonly Action _reportLinkFailure;

        internal HeartbeatMonitor(IRegisteredSessionContext session, Stopwatch clock,
            Func<IHeartbeatCallback, bool> isKnownCallback, Action reportLinkFailure)
        {
            _session = session;
            _clock = clock;
            _isKnownCallback = isKnownCallback;
            _reportLinkFailure = reportLinkFailure;
        }

        internal long NextSendAt { get; set; }

        internal bool PulseLink(HeartbeatLink link)
        {
            bool wasPulsed = false;

            if (IsLinkReadyForHeartbeat(link))
            {
                long now = _clock.ElapsedMilliseconds;
                InitializeHeartbeatScheduleIfNeeded(link.Callback, link.OffsetMilliseconds, now);

                if (now - link.Callback.Heartbeat.LastHeartbeatEchoAt >= HeartbeatSilenceMilliseconds)
                {
                    _log.WarnFormat("Se agotó el plazo de confirmación del heartbeat de {0}; se cerrará el canal.",
                        link.Send.Method.Name);
                    CloseFailedLink(link);
                    wasPulsed = true;
                }
                else if (now >= link.Callback.Heartbeat.HeartbeatDue.Value && now >= NextSendAt)
                {
                    SendHeartbeatPacket(link, now);
                    wasPulsed = true;
                }
            }

            return wasPulsed;
        }

        internal bool TryAcceptEcho(IHeartbeatCallback callback, int sequence, OperationResult heartbeatResult)
        {
            long now = _clock.ElapsedMilliseconds;
            bool isExpected = IsExpectedHeartbeatEcho(callback, sequence, now);

            if (isExpected)
            {
                callback.Heartbeat.PendingHeartbeat = NoHeartbeatSequence;

                bool hasSuccessfulEcho = heartbeatResult != null && heartbeatResult.IsSuccess;

                if (hasSuccessfulEcho)
                {
                    callback.Heartbeat.ConfirmedHeartbeat = sequence;
                    callback.Heartbeat.LastHeartbeatEchoAt = now;
                }
            }

            return isExpected;
        }

        private bool IsLinkReadyForHeartbeat(HeartbeatLink link)
        {
            bool isReady = false;
            if (HasCallbackAndSend(link) && HasChannelAndClose(link))
            {
                isReady = TryReadChannelState(link.Channel, out CommunicationState state)
                    && state == CommunicationState.Opened;
                if (state == CommunicationState.Faulted || state == CommunicationState.Closed)
                {
                    CloseFailedLink(link);
                }
            }

            return isReady;
        }

        private static bool HasCallbackAndSend(HeartbeatLink link)
        {
            return link.Callback != null && link.Send != null;
        }

        private static bool HasChannelAndClose(HeartbeatLink link)
        {
            return link.Channel != null && link.Close != null;
        }

        private static bool TryReadChannelState(IClientChannel channel, out CommunicationState state)
        {
            bool wasRead = false;
            state = CommunicationState.Faulted;
            try
            {
                state = channel.State;
                wasRead = true;
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Warn("El canal del heartbeat ya fue liberado.", disposedException);
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn("No se pudo leer el estado del canal del heartbeat.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Warn("Se agotó el tiempo al consultar el canal del heartbeat.", timeoutException);
            }

            return wasRead;
        }

        private static void InitializeHeartbeatScheduleIfNeeded(IHeartbeatCallback callback, int offset, long now)
        {
            if (!callback.Heartbeat.HeartbeatDue.HasValue)
            {
                callback.Heartbeat.HeartbeatDue = now + offset;
                callback.Heartbeat.LastHeartbeatEchoAt = now;
            }
        }

        private void SendHeartbeatPacket(HeartbeatLink link, long now)
        {
            IHeartbeatCallback callback = link.Callback;
            NextSendAt = now + SendSpacingMilliseconds;
            callback.Heartbeat.HeartbeatDue = now + IntervalMilliseconds;
            callback.Heartbeat.PendingHeartbeat = ++callback.Heartbeat.HeartbeatSequence;
            int confirmed = callback.Heartbeat.ConfirmedHeartbeat;
            callback.Heartbeat.ConfirmedHeartbeat = NoHeartbeatSequence;

            void SendPacket()
            {
                link.Send(_session.SessionToken, callback.Heartbeat.PendingHeartbeat, confirmed);
            }

            bool wasRejected = false;
            try
            {
                wasRejected = !ConnectionTimeouts.Send(link.Channel, SendPacket, _heartbeatOperationTimeout);
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn(string.Format("Falló la comunicación del heartbeat de {0}; se cerrará el canal.",
                    link.Send.Method.Name), communicationException);
                CloseFailedLink(link);
            }
            catch (TimeoutException timeoutException)
            {
                HandleHeartbeatTimeout(link, timeoutException);
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Warn("El canal fue liberado durante el envío del heartbeat.", disposedException);
                CloseFailedLink(link);
            }

            if (wasRejected)
            {
                callback.Heartbeat.PendingHeartbeat = NoHeartbeatSequence;
                callback.Heartbeat.ConfirmedHeartbeat = confirmed;
            }
        }

        private void HandleHeartbeatTimeout(HeartbeatLink link, TimeoutException timeoutException)
        {
            if (!TryReadChannelState(link.Channel, out CommunicationState state) || state != CommunicationState.Opened)
            {
                _log.Warn(string.Format("Se agotó el tiempo del heartbeat de {0}; se cerrará el canal.",
                    link.Send.Method.Name), timeoutException);
                CloseFailedLink(link);
            }
            else
            {
                _log.Debug(string.Format("Se agotó el tiempo del heartbeat de {0}; el canal permanece abierto.",
                    link.Send.Method.Name), timeoutException);
            }
        }

        private void CloseFailedLink(HeartbeatLink link)
        {
            if (_isKnownCallback(link.Callback))
            {
                try
                {
                    link.Close();
                }
                finally
                {
                    _reportLinkFailure();
                }
            }
        }

        private bool IsExpectedHeartbeatEcho(IHeartbeatCallback callback, int sequence, long now)
        {
            bool isMatchingSequence = callback != null && IsPendingSequence(callback, sequence);
            bool isWithinDeadline = callback != null && IsBeforeHeartbeatDue(callback, now);
            bool isExpected = isMatchingSequence && isWithinDeadline && _isKnownCallback(callback);

            return isExpected;
        }

        private static bool IsPendingSequence(IHeartbeatCallback callback, int sequence)
        {
            return sequence > NoHeartbeatSequence && callback.Heartbeat.PendingHeartbeat == sequence;
        }

        private static bool IsBeforeHeartbeatDue(IHeartbeatCallback callback, long now)
        {
            return callback.Heartbeat.HeartbeatDue.HasValue && now < callback.Heartbeat.HeartbeatDue.Value;
        }
    }
}