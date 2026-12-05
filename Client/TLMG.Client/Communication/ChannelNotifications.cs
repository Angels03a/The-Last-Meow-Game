using System;
using System.Windows.Threading;

using log4net;

namespace TLMG.Client.Communication
{
    internal sealed class ChannelNotifications
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(ChannelNotifications));
        private readonly Dispatcher _interfaceDispatcher;
        private readonly FriendsChannel _friendsChannel;
        private readonly LobbyChannel _lobbyChannel;
        private readonly ChatChannel _chatChannel;
        private readonly MatchSubscription _matchSubscription;
        private readonly FriendsSubscription _friendsSubscription;
        private readonly LobbyLifecycle _lobbyLifecycle;
        private readonly ChatConnection _chatConnection;
        private readonly Action _reportLinkFailure;

        internal ChannelNotifications(Dispatcher interfaceDispatcher, FriendsChannel friendsChannel,
            LobbyChannel lobbyChannel, ChatChannel chatChannel, MatchSubscription matchSubscription,
            FriendsSubscription friendsSubscription, LobbyLifecycle lobbyLifecycle, ChatConnection chatConnection,
            Action reportLinkFailure)
        {
            _interfaceDispatcher = interfaceDispatcher;
            _friendsChannel = friendsChannel;
            _lobbyChannel = lobbyChannel;
            _chatChannel = chatChannel;
            _matchSubscription = matchSubscription;
            _friendsSubscription = friendsSubscription;
            _lobbyLifecycle = lobbyLifecycle;
            _chatConnection = chatConnection;
            _reportLinkFailure = reportLinkFailure;
        }

        internal void RunOnInterface(Action action)
        {
            _interfaceDispatcher.BeginInvoke(action);
        }

        internal void RunOnInterfaceIfCurrent(IHeartbeatCallback callback, Action notification)
        {
            void DeliverCurrentNotification()
            {
                RunIfCurrentCallback(callback, notification);
            }

            RunOnInterface(DeliverCurrentNotification);
        }

        private void RunIfCurrentCallback(IHeartbeatCallback callback, Action notification)
        {
            bool isCurrentCallback = callback != null
                && (ReferenceEquals(callback, _friendsChannel.Callback)
                    || ReferenceEquals(callback, _lobbyChannel.Callback));

            if (isCurrentCallback)
            {
                notification();
            }
            else
            {
                _log.Debug("Se ignoró un aviso de un canal con el servidor que ya no está vigente.");
            }
        }

        internal void OnMatchChannelEnded(object sender, EventArgs eventArguments)
        {
            void CloseEndedChannel()
            {
                if (_matchSubscription.CloseIfCurrent(sender))
                {
                    _reportLinkFailure();
                }
            }

            RunOnInterface(CloseEndedChannel);
        }

        internal void OnServerChannelEnded(object sender, EventArgs eventArguments)
        {
            void HandleEndedChannel()
            {
                if (DisconnectIfCurrentChannelEnded(sender))
                {
                    _reportLinkFailure();
                }
                else
                {
                    _log.Debug("Se ignoró el cierre de un canal con el servidor que ya no está vigente.");
                }
            }

            RunOnInterface(HandleEndedChannel);
        }

        internal bool DisconnectIfCurrentChannelEnded(object channel)
        {
            bool isFriendsChannel = ReferenceEquals(channel, _friendsChannel.Channel);
            bool isCurrentChannel = isFriendsChannel || ReferenceEquals(channel, _lobbyChannel.Channel);
            bool isChatChannel = _chatChannel.IsAvailable && ReferenceEquals(channel, _chatChannel.Channel);

            if (isChatChannel)
            {
                _chatConnection.Close();
            }
            else if (isFriendsChannel)
            {
                _friendsSubscription.Close();
            }
            else if (isCurrentChannel)
            {
                _lobbyLifecycle.Close();
            }

            bool wasCurrentChannel = isChatChannel || isCurrentChannel;

            return wasCurrentChannel;
        }
    }
}