using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        public event EventHandler<ServerEventArgs<string>> ChatErrorReceived;

        public event EventHandler<ServerEventArgs<ChatMessage>> ChatMessageReceived;

        public event EventHandler ChatAvailabilityChanged;

        public bool IsChatSubscribed { get; private set; }

        public bool SendChatMessage(string messageText)
        {
            bool wasMessageSent = false;
            bool hasChatRoom = CurrentRoom != null && IsChatSubscribed;

            if (hasChatRoom && _chatChannel.IsAvailable)
            {
                OperationSendChatMessageRequest chatRequest = new OperationSendChatMessageRequest
                {
                    ClientMessageId = Guid.NewGuid(),
                    RoomId = CurrentRoom.RoomId,
                    Text = messageText
                };
                void SendMessage()
                {
                    _chatChannel.SendMessage(_sessionToken, chatRequest);
                }

                wasMessageSent = TrySend(SendMessage,
                    "enviar un mensaje de chat", CloseChatChannel);
            }

            return wasMessageSent;
        }

        internal void NotifyChatSubscriptionResult(ChatCallback callback, OperationResult chatResult)
        {
            if (IsCurrentChatCallback(callback))
            {
                chatResult = NormalizeOperationResult(chatResult);
                IsChatSubscribed = chatResult.IsSuccess;
                _chatSubscriptionUntil = null;
                if (IsChatSubscribed)
                {
                    _chatRecoveryAttempts = 0;
                }
                ChatAvailabilityChanged?.Invoke(this, EventArgs.Empty);
                if (!chatResult.IsSuccess)
                {
                    CloseChatChannel();
                    ChatErrorReceived?.Invoke(this, new ServerEventArgs<string>(chatResult.ErrorKey));
                }
            }
        }

        internal void NotifyChatSendResult(ChatCallback callback, OperationSendChatMessageResult chatResult)
        {
            if (IsCurrentChatCallback(callback) && chatResult != null)
            {
                chatResult = NormalizeOperationResult(chatResult);
                if (chatResult.IsSuccess)
                {
                    chatResult = new OperationSendChatMessageResult
                    {
                        IsSuccess = false,
                        ErrorKey = "Common_UnexpectedError"
                    };
                }
                ChatErrorReceived?.Invoke(this, new ServerEventArgs<string>(chatResult.ErrorKey));
            }
        }

        internal void NotifyChatMessageReceived(ChatCallback callback, ChatMessage chatMessage)
        {
            if (IsCurrentChatCallback(callback) && chatMessage != null)
            {
                if (chatMessage.RoomId == CurrentRoom.RoomId)
                {
                    ChatMessageReceived?.Invoke(this, new ServerEventArgs<ChatMessage>(chatMessage));
                }
            }
        }

        private bool IsCurrentChatCallback(ChatCallback callback)
        {
            bool isCurrentCallback = ReferenceEquals(callback, _chatChannel.Callback)
                && _chatChannel.IsAvailable;
            bool hasCurrentRoom = isCurrentCallback && CurrentRoom != null;
            return hasCurrentRoom;
        }

        public void RetryChatConnection()
        {
            if (!_chatChannel.IsAvailable && HasRegisteredSession && CurrentRoom != null)
            {
                _chatRecoveryAttempts = 0;
            }
        }

        private void OpenChatForCurrentRoom()
        {
            void OpenChannel()
            {
                _chatChannel.Open(new ChatCallback(this));
            }

            void SubscribeToChat()
            {
                _chatChannel.Subscribe(_sessionToken);
            }

            void SendSubscription()
            {
                SendConnectionRequest(_chatChannel.Channel, SubscribeToChat);
            }

            bool needsChatChannel = !_chatChannel.IsAvailable && HasRegisteredSession;
            if (needsChatChannel && CurrentRoom != null)
            {
                bool wasChannelOpened = TrySend(OpenChannel,
                    "abrir el canal de chat", CloseChatChannel);
                if (wasChannelOpened)
                {
                    _chatSubscriptionUntil = _heartbeatClock.ElapsedMilliseconds + RecoveryReplyMilliseconds;
                    TrySend(SendSubscription, "suscribirse al chat", CloseChatChannel);
                }
            }
        }

        private void CloseChatChannel()
        {
            IsChatSubscribed = false;
            _chatSubscriptionUntil = null;
            _chatChannel.Abort();
            ChatAvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}