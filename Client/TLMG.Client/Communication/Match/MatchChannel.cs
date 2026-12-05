using System;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchChannel
    {
        private readonly EventHandler _channelEnded;
        private readonly Action<ICommunicationObject> _openConnection;
        private MatchManagerClient _client;

        internal MatchChannel(EventHandler channelEnded, Action<ICommunicationObject> openConnection)
        {
            _channelEnded = channelEnded;
            _openConnection = openConnection;
        }

        internal IMatchManager Operations { get { return _client; } }

        internal bool IsAvailable { get { return _client != null; } }

        internal IClientChannel Channel { get; private set; }

        internal MatchCallback Callback { get; private set; }

        internal void Open(MatchCallback callback)
        {
            Callback = callback;
            _client = new MatchManagerClient(new InstanceContext(callback));
            Channel = _client.InnerChannel;
            Channel.Closed += _channelEnded;
            Channel.Faulted += _channelEnded;
            _openConnection(_client);
        }

        internal HeartbeatLink CreateHeartbeatLink(int offsetMilliseconds, Action close)
        {
            HeartbeatLink link = new HeartbeatLink(Callback, Channel, offsetMilliseconds,
                _client.MatchHeartbeat, close);

            return link;
        }

        internal bool IsCurrentCallback(MatchActionCallback callback)
        {
            bool isCurrent = ReferenceEquals(callback, Callback) && IsAvailable;

            return isCurrent;
        }

        internal void Abort()
        {
            MatchManagerClient client = _client;

            if (Channel != null)
            {
                Channel.Closed -= _channelEnded;
                Channel.Faulted -= _channelEnded;
            }

            _client = null;
            Channel = null;
            Callback = null;
            ChannelCloser.Abort(client);
        }
    }
}