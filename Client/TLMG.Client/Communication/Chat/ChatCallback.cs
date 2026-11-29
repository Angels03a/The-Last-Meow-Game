using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ChatCallback : IChatManagerCallback, IHeartbeatCallback
    {
        private readonly ServerConnectionManager _connection;
        private readonly ChatConnection _chatConnection;

        internal ChatCallback(ServerConnectionManager connection, ChatConnection chatConnection)
        {
            _connection = connection;
            _chatConnection = chatConnection;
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
                _chatConnection.NotifySubscriptionResult(this, chatResult);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void SendChatMessageResult(OperationSendChatMessageResult chatResult)
        {
            void DeliverNotification()
            {
                _chatConnection.NotifySendResult(this, chatResult);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void OnChatMessageReceived(ChatMessage chatMessage)
        {
            void DeliverNotification()
            {
                _chatConnection.NotifyMessageReceived(this, chatMessage);
            }

            _connection.RunOnInterface(DeliverNotification);
        }
    }
}