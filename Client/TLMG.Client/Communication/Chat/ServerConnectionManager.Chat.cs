using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        public event EventHandler<ServerEventArgs<string>> ChatErrorReceived
        {
            add { _chatConnection.ChatErrorReceived += value; }
            remove { _chatConnection.ChatErrorReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<ChatMessage>> ChatMessageReceived
        {
            add { _chatConnection.ChatMessageReceived += value; }
            remove { _chatConnection.ChatMessageReceived -= value; }
        }

        public event EventHandler ChatAvailabilityChanged
        {
            add { _chatConnection.ChatAvailabilityChanged += value; }
            remove { _chatConnection.ChatAvailabilityChanged -= value; }
        }

        public bool IsChatSubscribed { get { return _chatConnection.IsSubscribed; } }

        public bool SendChatMessage(string messageText)
        {
            bool wasSent = _chatConnection.SendMessage(messageText);

            return wasSent;
        }

        public void RetryChatConnection()
        {
            _chatConnection.Retry();
        }
    }
}