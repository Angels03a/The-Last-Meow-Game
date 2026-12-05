using System;
using System.Diagnostics;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class HeartbeatConnections
    {
        private const int FriendsHeartbeatOffsetMilliseconds = 0;
        private const int LobbyHeartbeatOffsetMilliseconds = 750;
        private const int ChatHeartbeatOffsetMilliseconds = 1500;
        private const int MatchHeartbeatOffsetMilliseconds = 2250;
        private readonly FriendsChannel _friendsChannel;
        private readonly LobbyChannel _lobbyChannel;
        private readonly ChatChannel _chatChannel;
        private readonly MatchChannel _matchChannel;
        private readonly FriendsSubscription _friendsSubscription;
        private readonly ChatConnection _chatConnection;
        private readonly MatchSubscription _matchSubscription;
        private readonly ChannelNotifications _channelNotifications;
        private readonly Action _disconnectAndNotify;

        internal HeartbeatConnections(SessionState session, Stopwatch clock, FriendsChannel friendsChannel,
            LobbyChannel lobbyChannel, ChatChannel chatChannel, MatchChannel matchChannel,
            FriendsSubscription friendsSubscription, ChatConnection chatConnection, MatchSubscription matchSubscription,
            ChannelNotifications channelNotifications, Action disconnectAndNotify, Action reportLinkFailure)
        {
            _friendsChannel = friendsChannel;
            _lobbyChannel = lobbyChannel;
            _chatChannel = chatChannel;
            _matchChannel = matchChannel;
            _friendsSubscription = friendsSubscription;
            _chatConnection = chatConnection;
            _matchSubscription = matchSubscription;
            _channelNotifications = channelNotifications;
            _disconnectAndNotify = disconnectAndNotify;
            Monitor = new HeartbeatMonitor(session, clock, IsKnownHeartbeatCallback, reportLinkFailure);
        }

        internal HeartbeatMonitor Monitor { get; }

        internal void PulseNextActiveLink()
        {
            bool wasPulsed = false;

            if (_friendsChannel.IsAvailable)
            {
                wasPulsed = Monitor.PulseLink(_friendsChannel.CreateHeartbeatLink(
                    FriendsHeartbeatOffsetMilliseconds, _friendsSubscription.Close));
            }

            if (!wasPulsed && _lobbyChannel.IsAvailable)
            {
                IClientChannel channel = _lobbyChannel.Channel;

                void CloseLobbyLink()
                {
                    _channelNotifications.DisconnectIfCurrentChannelEnded(channel);
                }

                wasPulsed = Monitor.PulseLink(_lobbyChannel.CreateHeartbeatLink(
                    LobbyHeartbeatOffsetMilliseconds, CloseLobbyLink));
            }

            if (!wasPulsed && _chatChannel.IsAvailable)
            {
                wasPulsed = Monitor.PulseLink(_chatChannel.CreateHeartbeatLink(
                    ChatHeartbeatOffsetMilliseconds, _chatConnection.Close));
            }

            if (!wasPulsed && _matchChannel.IsAvailable)
            {
                IClientChannel channel = _matchChannel.Channel;

                void CloseMatchLink()
                {
                    _matchSubscription.CloseIfCurrent(channel);
                }

                Monitor.PulseLink(_matchChannel.CreateHeartbeatLink(
                    MatchHeartbeatOffsetMilliseconds, CloseMatchLink));
            }
        }

        internal void NotifyHeartbeatEcho(IHeartbeatCallback callback, int sequence, OperationResult heartbeatResult)
        {
            bool isExpected = Monitor.TryAcceptEcho(callback, sequence, heartbeatResult);

            bool hasExpectedResult = isExpected && heartbeatResult != null;
            bool wasEchoRejected = hasExpectedResult && !heartbeatResult.IsSuccess;

            if (wasEchoRejected && heartbeatResult.ErrorKey == SessionState.InvalidSessionErrorKey)
            {
                _disconnectAndNotify();
            }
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