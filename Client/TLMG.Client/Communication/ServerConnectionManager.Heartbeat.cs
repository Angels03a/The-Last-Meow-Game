using System;
using System.Diagnostics;
using System.ServiceModel;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        private const int FriendsHeartbeatOffsetMilliseconds = 0;
        private const int LobbyHeartbeatOffsetMilliseconds = 750;
        private const int ChatHeartbeatOffsetMilliseconds = 1500;
        private const int MatchHeartbeatOffsetMilliseconds = 2250;
        private readonly Stopwatch _heartbeatClock = Stopwatch.StartNew();
        private readonly HeartbeatMonitor _heartbeatMonitor;
        private readonly HeartbeatSupervisor _heartbeatSupervisor;

        private void PulseNextActiveLink()
        {
            bool wasPulsed = false;

            if (_friendsChannel.IsAvailable)
            {
                wasPulsed = _heartbeatMonitor.PulseLink(_friendsChannel.CreateHeartbeatLink(
                    FriendsHeartbeatOffsetMilliseconds, CloseFriendsChannel));
            }

            if (!wasPulsed && _lobbyChannel.IsAvailable)
            {
                IClientChannel channel = _lobbyChannel.Channel;

                void CloseLobbyLink()
                {
                    DisconnectIfCurrentChannelEnded(channel);
                }

                wasPulsed = _heartbeatMonitor.PulseLink(_lobbyChannel.CreateHeartbeatLink(
                    LobbyHeartbeatOffsetMilliseconds, CloseLobbyLink));
            }

            if (!wasPulsed && _chatChannel.IsAvailable)
            {
                wasPulsed = _heartbeatMonitor.PulseLink(_chatChannel.CreateHeartbeatLink(
                    ChatHeartbeatOffsetMilliseconds, _chatConnection.Close));
            }

            if (!wasPulsed && _matchChannel.IsAvailable)
            {
                IClientChannel channel = _matchChannel.Channel;

                void CloseMatchLink()
                {
                    _matchSubscription.CloseIfCurrent(channel);
                }

                _heartbeatMonitor.PulseLink(_matchChannel.CreateHeartbeatLink(
                    MatchHeartbeatOffsetMilliseconds, CloseMatchLink));
            }
        }

        internal void NotifyHeartbeatEcho(IHeartbeatCallback callback, int sequence, string errorKey)
        {
            bool isExpected = _heartbeatMonitor.TryAcceptEcho(callback, sequence, errorKey);

            if (isExpected && errorKey == SessionState.InvalidSessionErrorKey)
            {
                DisconnectAndNotifyConnectionLost();
            }
        }

        private void ScheduleRecovery(long nextStepAt)
        {
            _recoveryCoordinator.NextStepAt = nextStepAt;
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