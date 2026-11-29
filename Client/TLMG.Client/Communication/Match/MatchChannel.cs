using System;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchChannel
    {
        private readonly EventHandler _channelEnded;
        private readonly Action<ICommunicationObject> _openConnection;

        internal MatchChannel(EventHandler channelEnded, Action<ICommunicationObject> openConnection)
        {
            _channelEnded = channelEnded;
            _openConnection = openConnection;
        }

        internal MatchManagerClient Client { get; private set; }

        internal bool IsAvailable { get { return Client != null; } }

        internal IClientChannel Channel { get; private set; }

        internal MatchCallback Callback { get; private set; }

        internal void Open(MatchCallback callback)
        {
            Callback = callback;
            Client = new MatchManagerClient(new InstanceContext(callback));
            Channel = Client.InnerChannel;
            Channel.Closed += _channelEnded;
            Channel.Faulted += _channelEnded;
            _openConnection(Client);
        }

        internal HeartbeatLink CreateHeartbeatLink(int offsetMilliseconds, Action close)
        {
            HeartbeatLink link = new HeartbeatLink(Callback, Channel, offsetMilliseconds,
                Client.MatchHeartbeat, close);

            return link;
        }

        internal void Abort()
        {
            MatchManagerClient client = Client;

            if (Channel != null)
            {
                Channel.Closed -= _channelEnded;
                Channel.Faulted -= _channelEnded;
            }

            Client = null;
            Channel = null;
            Callback = null;
            client?.Abort();
        }
    }
}