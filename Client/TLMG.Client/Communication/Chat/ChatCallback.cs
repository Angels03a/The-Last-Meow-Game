using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ChatCallback : IChatManagerCallback, IHeartbeatCallback
    {
        private readonly ChannelNotifications _dispatch;
        private readonly HeartbeatConnections _heartbeat;
        private readonly ChatConnection _chatConnection;

        internal ChatCallback(ChannelNotifications dispatch, HeartbeatConnections heartbeat,
            ChatConnection chatConnection)
        {
            _dispatch = dispatch;
            _heartbeat = heartbeat;
            _chatConnection = chatConnection;
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void ChatHeartbeatEcho(int sequence, OperationResult heartbeatResult)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, heartbeatResult);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToChatResult(OperationResult subscriptionResult)
        {
            void DeliverNotification()
            {
                _chatConnection.NotifySubscriptionResult(this, subscriptionResult);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void SendChatMessageResult(ChatMessageRejection rejection)
        {
            void DeliverNotification()
            {
                _chatConnection.NotifySendResult(this, rejection);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void OnChatMessageReceived(ChatMessage chatMessage)
        {
            void DeliverNotification()
            {
                _chatConnection.NotifyMessageReceived(this, chatMessage);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }
    }
}