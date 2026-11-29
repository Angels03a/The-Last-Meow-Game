using System;
using System.Diagnostics;
using System.ServiceModel;
using System.Windows.Threading;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        private const int HeartbeatIntervalMilliseconds = 3000;
        private const int HeartbeatSilenceMilliseconds = 9000;
        private const int HeartbeatTimerIntervalMilliseconds = 100;
        private const int HeartbeatSendSpacingDivisor = 6;
        private const int RecoveryStepSpacingDivisor = 3;
        private const int FriendsHeartbeatOffsetMilliseconds = 0;
        private const int LobbyHeartbeatOffsetMilliseconds = 750;
        private const int ChatHeartbeatOffsetMilliseconds = 1500;
        private const int MatchHeartbeatOffsetMilliseconds = 2250;
        private const int NoHeartbeatSequence = 0;
        private const long NoScheduledHeartbeat = 0;
        private static readonly TimeSpan _heartbeatOperationTimeout = TimeSpan.FromMilliseconds(250);
        private readonly Stopwatch _heartbeatClock = Stopwatch.StartNew();
        private DispatcherTimer _heartbeatTimer;
        private long _nextHeartbeatSendAt;

        private void StartHeartbeat()
        {
            if (_heartbeatTimer == null)
            {
                _heartbeatTimer = new DispatcherTimer(DispatcherPriority.Background, _interfaceDispatcher)
                {
                    Interval = TimeSpan.FromMilliseconds(HeartbeatTimerIntervalMilliseconds)
                };
                _heartbeatTimer.Tick += OnHeartbeatTick;
            }
            _heartbeatTimer.Start();
        }

        private void StopHeartbeat()
        {
            _heartbeatTimer?.Stop();
            _nextHeartbeatSendAt = NoScheduledHeartbeat;
        }

        private void OnHeartbeatTick(object sender, EventArgs args)
        {
            _moderationChannel.CheckTimeout();
            if (!HasSession)
            {
                _heartbeatTimer.Stop();
            }
            else if (AdvanceConnectionRecovery(_heartbeatClock.ElapsedMilliseconds))
            {
                long now = _heartbeatClock.ElapsedMilliseconds;
                _nextHeartbeatSendAt = now + HeartbeatIntervalMilliseconds / HeartbeatSendSpacingDivisor;
                _nextRecoveryStepAt = now + HeartbeatIntervalMilliseconds / RecoveryStepSpacingDivisor;
            }
            else
            {
                PulseNextActiveLink();
            }
        }

        private void PulseNextActiveLink()
        {
            bool wasPulsed = false;

            if (_friendsChannel.IsAvailable)
            {
                wasPulsed = PulseLink(_friendsChannel.CreateHeartbeatLink(
                    FriendsHeartbeatOffsetMilliseconds, CloseFriendsChannel));
            }

            if (!wasPulsed && _lobbyChannel.IsAvailable)
            {
                IClientChannel channel = _lobbyChannel.Channel;

                void CloseLobbyLink()
                {
                    DisconnectIfCurrentChannelEnded(channel);
                }

                wasPulsed = PulseLink(_lobbyChannel.CreateHeartbeatLink(
                    LobbyHeartbeatOffsetMilliseconds, CloseLobbyLink));
            }

            if (!wasPulsed && _chatChannel.IsAvailable)
            {
                wasPulsed = PulseLink(_chatChannel.CreateHeartbeatLink(
                    ChatHeartbeatOffsetMilliseconds, _chatConnection.Close));
            }

            if (!wasPulsed && _matchChannel.IsAvailable)
            {
                IClientChannel channel = _matchChannel.Channel;

                void CloseMatchLink()
                {
                    _matchSubscription.CloseIfCurrent(channel);
                }

                PulseLink(_matchChannel.CreateHeartbeatLink(MatchHeartbeatOffsetMilliseconds, CloseMatchLink));
            }
        }

        private bool PulseLink(HeartbeatLink link)
        {
            bool wasPulsed = false;

            if (IsLinkReadyForHeartbeat(link))
            {
                long now = _heartbeatClock.ElapsedMilliseconds;
                InitializeHeartbeatScheduleIfNeeded(link.Callback, link.OffsetMilliseconds, now);

                if (now - link.Callback.Heartbeat.LastHeartbeatEchoAt >= HeartbeatSilenceMilliseconds)
                {
                    _log.WarnFormat("Se agotó el plazo de confirmación del heartbeat de {0}; se cerrará el canal.",
                        link.Send.Method.Name);
                    link.Channel.Abort();
                    link.Close();
                    wasPulsed = true;
                }
                else if (now >= link.Callback.Heartbeat.HeartbeatDue.Value && now >= _nextHeartbeatSendAt)
                {
                    SendHeartbeatPacket(link, now);
                    wasPulsed = true;
                }
            }

            return wasPulsed;
        }

        private static bool IsLinkReadyForHeartbeat(HeartbeatLink link)
        {
            bool hasCallbackAndSender = link.Callback != null && link.Send != null;
            bool isChannelOpened = link.Channel != null && link.Channel.State == CommunicationState.Opened;
            bool isReady = hasCallbackAndSender && isChannelOpened;

            return isReady;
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
            IClientChannel channel = link.Channel;
            _nextHeartbeatSendAt = now + HeartbeatIntervalMilliseconds / HeartbeatSendSpacingDivisor;
            callback.Heartbeat.HeartbeatDue = now + HeartbeatIntervalMilliseconds;
            callback.Heartbeat.PendingHeartbeat = ++callback.Heartbeat.HeartbeatSequence;
            int confirmed = callback.Heartbeat.ConfirmedHeartbeat;
            callback.Heartbeat.ConfirmedHeartbeat = NoHeartbeatSequence;
            TimeSpan originalTimeout = channel.OperationTimeout;

            try
            {
                channel.OperationTimeout = _heartbeatOperationTimeout;
                link.Send(_sessionToken, callback.Heartbeat.PendingHeartbeat, confirmed);
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn(string.Format("Falló la comunicación del heartbeat de {0}; se cerrará el canal.",
                    link.Send.Method.Name), communicationException);
                channel.Abort();
                link.Close();
            }
            catch (TimeoutException timeoutException)
            {
                HandleHeartbeatTimeout(link, timeoutException);
            }
            finally
            {
                RestoreOperationTimeoutIfOpened(channel, originalTimeout);
            }
        }

        private static void HandleHeartbeatTimeout(HeartbeatLink link, TimeoutException timeoutException)
        {
            if (link.Channel.State != CommunicationState.Opened)
            {
                _log.Warn(string.Format("Se agotó el tiempo del heartbeat de {0}; se cerrará el canal.",
                    link.Send.Method.Name), timeoutException);
                link.Channel.Abort();
                link.Close();
            }
            else
            {
                _log.Debug(string.Format("Se agotó el tiempo del heartbeat de {0}; el canal permanece abierto.",
                    link.Send.Method.Name), timeoutException);
            }
        }

        private static void RestoreOperationTimeoutIfOpened(IClientChannel channel, TimeSpan originalTimeout)
        {
            if (channel.State == CommunicationState.Opened)
            {
                channel.OperationTimeout = originalTimeout;
            }
        }

        internal void NotifyHeartbeatEcho(IHeartbeatCallback callback, int sequence, string errorKey)
        {
            long now = _heartbeatClock.ElapsedMilliseconds;

            if (IsExpectedHeartbeatEcho(callback, sequence, now))
            {
                callback.Heartbeat.PendingHeartbeat = NoHeartbeatSequence;
                if (errorKey == InvalidSessionErrorKey)
                {
                    DisconnectAndNotifyConnectionLost();
                }
                else if (string.IsNullOrEmpty(errorKey))
                {
                    callback.Heartbeat.ConfirmedHeartbeat = sequence;
                    callback.Heartbeat.LastHeartbeatEchoAt = now;
                }
            }
        }

        private bool IsExpectedHeartbeatEcho(IHeartbeatCallback callback, int sequence, long now)
        {
            bool isMatchingSequence = callback != null && sequence > NoHeartbeatSequence
                && callback.Heartbeat.PendingHeartbeat == sequence;
            bool isWithinDeadline = callback != null && callback.Heartbeat.HeartbeatDue.HasValue
                && now < callback.Heartbeat.HeartbeatDue.Value;
            bool isExpected = isMatchingSequence && isWithinDeadline && IsKnownHeartbeatCallback(callback);

            return isExpected;
        }

        private bool IsKnownHeartbeatCallback(IHeartbeatCallback callback)
        {
            bool isSocialOrLobbyCallback = ReferenceEquals(callback, _friendsChannel.Callback)
                || ReferenceEquals(callback, _lobbyChannel.Callback);
            bool isSessionActivityCallback = ReferenceEquals(callback, _chatChannel.Callback)
                || ReferenceEquals(callback, _matchChannel.Callback);
            bool isKnownCallback = isSocialOrLobbyCallback || isSessionActivityCallback;

            return isKnownCallback;
        }
    }
}