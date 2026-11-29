using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ChatConnection
    {
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private readonly ServerConnectionManager _connection;
        private readonly ChatChannel _channel;
        private readonly Stopwatch _clock;

        internal ChatConnection(ServerConnectionManager connection, ChatChannel channel, Stopwatch clock)
        {
            _connection = connection;
            _channel = channel;
            _clock = clock;
        }

        internal event EventHandler<ServerEventArgs<string>> ChatErrorReceived;

        internal event EventHandler<ServerEventArgs<ChatMessage>> ChatMessageReceived;

        internal event EventHandler ChatAvailabilityChanged;

        internal bool IsSubscribed { get; private set; }

        internal long? SubscriptionUntil { get; private set; }

        internal int RecoveryAttempts { get; set; }

        internal bool SendMessage(string messageText)
        {
            bool wasSent = false;
            bool hasChatRoom = _connection.CurrentRoom != null && IsSubscribed;

            if (hasChatRoom && _channel.IsAvailable)
            {
                OperationSendChatMessageRequest request = new OperationSendChatMessageRequest
                {
                    ClientMessageId = Guid.NewGuid(),
                    RoomId = _connection.CurrentRoom.RoomId,
                    Text = messageText
                };

                void Send()
                {
                    _channel.SendMessage(_connection.SessionToken, request);
                }

                wasSent = _connection.TrySend(Send, "enviar un mensaje de chat", Close);
            }

            return wasSent;
        }

        internal void NotifySubscriptionResult(ChatCallback callback, OperationResult result)
        {
            if (IsCurrentCallback(callback))
            {
                result = ServerConnectionManager.NormalizeOperationResult(result);
                IsSubscribed = result.IsSuccess;
                SubscriptionUntil = null;

                if (IsSubscribed)
                {
                    RecoveryAttempts = 0;
                }

                ChatAvailabilityChanged?.Invoke(_connection, EventArgs.Empty);

                if (!result.IsSuccess)
                {
                    Close();
                    ChatErrorReceived?.Invoke(_connection, new ServerEventArgs<string>(result.ErrorKey));
                }
            }
        }

        internal void NotifySendResult(ChatCallback callback, OperationSendChatMessageResult result)
        {
            if (IsCurrentCallback(callback) && result != null)
            {
                result = ServerConnectionManager.NormalizeOperationResult(result);
                string errorKey = result.ErrorKey;

                if (result.IsSuccess)
                {
                    errorKey = UnexpectedErrorKey;
                }

                ChatErrorReceived?.Invoke(_connection, new ServerEventArgs<string>(errorKey));
            }
        }

        internal void NotifyMessageReceived(ChatCallback callback, ChatMessage message)
        {
            if (IsCurrentCallback(callback) && message != null)
            {
                if (message.RoomId == _connection.CurrentRoom.RoomId)
                {
                    ChatMessageReceived?.Invoke(_connection, new ServerEventArgs<ChatMessage>(message));
                }
            }
        }

        internal void Retry()
        {
            if (!_channel.IsAvailable && _connection.HasRegisteredSession && _connection.CurrentRoom != null)
            {
                RecoveryAttempts = 0;
            }
        }

        internal void Open(int replyMilliseconds)
        {
            void OpenChannel()
            {
                _channel.Open(new ChatCallback(_connection, this));
            }

            void Subscribe()
            {
                _channel.Subscribe(_connection.SessionToken);
            }

            void SendSubscription()
            {
                ServerConnectionManager.SendConnectionRequest(_channel.Channel, Subscribe);
            }

            bool needsChannel = !_channel.IsAvailable && _connection.HasRegisteredSession;
            if (needsChannel && _connection.CurrentRoom != null)
            {
                bool wasOpened = _connection.TrySend(OpenChannel, "abrir el canal de chat", Close);
                if (wasOpened)
                {
                    SubscriptionUntil = _clock.ElapsedMilliseconds + replyMilliseconds;
                    _connection.TrySend(SendSubscription, "suscribirse al chat", Close);
                }
            }
        }

        internal void Close()
        {
            IsSubscribed = false;
            SubscriptionUntil = null;
            _channel.Abort();
            ChatAvailabilityChanged?.Invoke(_connection, EventArgs.Empty);
        }

        internal void ResetRecovery()
        {
            RecoveryAttempts = 0;
            SubscriptionUntil = null;
        }

        private bool IsCurrentCallback(ChatCallback callback)
        {
            bool isCurrentCallback = ReferenceEquals(callback, _channel.Callback) && _channel.IsAvailable;
            bool hasCurrentRoom = isCurrentCallback && _connection.CurrentRoom != null;

            return hasCurrentRoom;
        }
    }
}