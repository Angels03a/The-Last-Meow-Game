using System;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyChannel
    {
        private readonly EventHandler _channelEnded;
        private readonly Action<ICommunicationObject> _openConnection;

        internal LobbyChannel(EventHandler channelEnded, Action<ICommunicationObject> openConnection)
        {
            _channelEnded = channelEnded;
            _openConnection = openConnection;
        }

        internal LobbyManagerClient Client { get; private set; }

        internal bool IsAvailable { get { return Client != null; } }

        internal IClientChannel Channel { get; private set; }

        internal LobbyCallback Callback { get; private set; }

        internal void Open(LobbyCallback callback)
        {
            Callback = callback;
            Client = new LobbyManagerClient(new InstanceContext(callback));
            Channel = Client.InnerChannel;
            Channel.Closed += _channelEnded;
            Channel.Faulted += _channelEnded;
            _openConnection(Client);
        }

        internal HeartbeatLink CreateHeartbeatLink(int offsetMilliseconds, Action close)
        {
            HeartbeatLink link = new HeartbeatLink(Callback, Channel, offsetMilliseconds,
                Client.LobbyHeartbeat, close);

            return link;
        }

        internal void Close()
        {
            LobbyManagerClient client = Detach();
            ChannelCloser.Close(client);
        }

        internal void Abort()
        {
            LobbyManagerClient client = Detach();
            client?.Abort();
        }

        private LobbyManagerClient Detach()
        {
            LobbyManagerClient client = Client;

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