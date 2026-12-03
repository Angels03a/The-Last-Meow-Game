using System;
using System.ServiceModel;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    public partial class ServiceImplementation : IChatManager
    {
        private bool _isChatChannelObserved;
        private string _chatChannelId;

        public void SubscribeToChat(string sessionToken)
        {
            LogChannelOperation("Chat", "SubscribeToChat", sessionToken);
            IChatManagerCallback callback = GetChatCallback();

            ResultWithNotification<OperationResult> chatSubscriptionDelivery =
                _chatService.SubscribeToChat(CreateChatCaller(sessionToken), callback);

            SafeNotify(NotifyCaller);

            void NotifyCaller()
            {
                callback.SubscribeToChatResult(chatSubscriptionDelivery.OperationResult);
            }
        }

        public void SendChatMessage(string sessionToken, ChatMessageSubmission chatMessageSubmission)
        {
            LogChannelOperation("Chat", "SendChatMessage", sessionToken);
            IChatManagerCallback callback = GetChatCallback();

            ResultWithNotification<ChatMessageRejection> chatMessageDelivery =
                _chatService.SendChatMessage(CreateChatCaller(sessionToken), chatMessageSubmission);

            if (chatMessageDelivery.OperationResult != null)
            {
                SafeNotify(NotifyCaller);
            }
            SafeNotifyAll(chatMessageDelivery.Notifications);

            void NotifyCaller()
            {
                callback.SendChatMessageResult(chatMessageDelivery.OperationResult);
            }
        }

        private IChatManagerCallback GetChatCallback()
        {
            IChatManagerCallback callback = OperationContext.Current.GetCallbackChannel<IChatManagerCallback>();
            ObserveChatChannel();

            return callback;
        }

        private SessionChannelCaller CreateChatCaller(string sessionToken)
        {
            SessionChannelCaller chatCaller = new SessionChannelCaller(sessionToken, _chatChannelId);

            return chatCaller;
        }

        private void ObserveChatChannel()
        {
            if (!_isChatChannelObserved)
            {
                IContextChannel chatChannel = OperationContext.Current.Channel;
                _chatChannelId = chatChannel.SessionId;
                chatChannel.Closed += OnChatChannelClosed;
                chatChannel.Faulted += OnChatChannelFaulted;
                _isChatChannelObserved = true;
            }
        }

        private void OnChatChannelClosed(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Chat", "Closed", sender);
            OnChatChannelEnded(sender, eventArguments);
        }

        private void OnChatChannelFaulted(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Chat", "Faulted", sender);
            OnChatChannelEnded(sender, eventArguments);
        }

        private void OnChatChannelEnded(object sender, EventArgs eventArguments)
        {
            _chatService.RemoveChatChannel(_chatChannelId);
        }

        void IChatManager.ChatHeartbeat(string sessionToken, int sequence, int confirmedSequence)
        {
            IChatManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IChatManagerCallback>();
            SessionChannelCaller caller = new SessionChannelCaller(sessionToken, _chatChannelId);
            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Chat, sequence, confirmedSequence);
            SafeNotifyAll(_sessionRegistry.ProcessHeartbeat(caller, pulse, callback.ChatHeartbeatEcho));
        }
    }
}