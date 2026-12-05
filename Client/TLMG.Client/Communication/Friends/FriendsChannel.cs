using System;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsChannel
    {
        private readonly EventHandler _channelEnded;
        private readonly Action<ICommunicationObject> _openConnection;

        internal FriendsChannel(EventHandler channelEnded, Action<ICommunicationObject> openConnection)
        {
            _channelEnded = channelEnded;
            _openConnection = openConnection;
        }

        internal FriendsManagerClient Client { get; private set; }

        internal IClientChannel Channel { get; private set; }

        internal FriendsCallback Callback { get; private set; }

        internal bool IsAvailable { get { return Client != null; } }

        internal HeartbeatLink CreateHeartbeatLink(int offsetMilliseconds, Action close)
        {
            HeartbeatLink link = new HeartbeatLink(Callback, Channel, offsetMilliseconds,
                Client.FriendsHeartbeat, close);

            return link;
        }

        internal void Open(FriendsCallback callback)
        {
            Callback = callback;
            Client = new FriendsManagerClient(new InstanceContext(callback));
            Channel = Client.InnerChannel;
            Channel.Closed += _channelEnded;
            Channel.Faulted += _channelEnded;
            _openConnection(Client);
        }

        internal void Close()
        {
            FriendsManagerClient client = Detach();
            ChannelCloser.Close(client);
        }

        internal void Abort()
        {
            FriendsManagerClient client = Detach();
            ChannelCloser.Abort(client);
        }

        private FriendsManagerClient Detach()
        {
            FriendsManagerClient client = Client;

            if (Channel != null)
            {
                Channel.Closed -= _channelEnded;
                Channel.Faulted -= _channelEnded;
            }

            Client = null;
            Channel = null;
            Callback = null;

            return client;
        }
    }
}