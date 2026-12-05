using System;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ChatChannel
    {
        private readonly EventHandler _channelEnded;
        private readonly Action<ICommunicationObject> _openConnection;
        private ChatManagerClient _client;

        internal ChatChannel(EventHandler channelEnded, Action<ICommunicationObject> openConnection)
        {
            _channelEnded = channelEnded;
            _openConnection = openConnection;
        }

        internal bool IsAvailable { get { return _client != null; } }

        internal IClientChannel Channel { get; private set; }

        internal ChatCallback Callback { get; private set; }

        internal void Open(ChatCallback callback)
        {
            Callback = callback;
            _client = new ChatManagerClient(new InstanceContext(callback));
            Channel = _client.InnerChannel;
            Channel.Closed += _channelEnded;
            Channel.Faulted += _channelEnded;
            _openConnection(_client);
        }

        internal void Subscribe(string sessionToken)
        {
            _client.SubscribeToChat(sessionToken);
        }

        internal void SendMessage(string sessionToken, ChatMessageSubmission request)
        {
            _client.SendChatMessage(sessionToken, request);
        }

        internal HeartbeatLink CreateHeartbeatLink(int offsetMilliseconds, Action close)
        {
            HeartbeatLink link = new HeartbeatLink(Callback, Channel, offsetMilliseconds,
                _client.ChatHeartbeat, close);

            return link;
        }

        internal void Abort()
        {
            ChatManagerClient client = _client;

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