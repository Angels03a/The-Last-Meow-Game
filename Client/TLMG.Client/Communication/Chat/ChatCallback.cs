using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ChatCallback : IChatManagerCallback, IHeartbeatCallback
    {
        private readonly ServerConnectionManager _connection;

        internal ChatCallback(ServerConnectionManager connection)
        {
            _connection = connection;
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void ChatHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _connection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToChatResult(OperationResult chatResult)
        {
            void DeliverNotification()
            {
                _connection.NotifyChatSubscriptionResult(this, chatResult);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void SendChatMessageResult(OperationSendChatMessageResult chatResult)
        {
            void DeliverNotification()
            {
                _connection.NotifyChatSendResult(this, chatResult);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void OnChatMessageReceived(ChatMessage chatMessage)
        {
            void DeliverNotification()
            {
                _connection.NotifyChatMessageReceived(this, chatMessage);
            }

            _connection.RunOnInterface(DeliverNotification);
        }
    }
}