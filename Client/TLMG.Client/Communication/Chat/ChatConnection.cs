using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ChatConnection
    {
        private readonly object _eventSender;
        private readonly SessionState _session;
        private readonly LobbyRoomState _roomState;
        private readonly Func<ChatCallback> _createCallback;
        private readonly ChatChannel _channel;
        private readonly Stopwatch _clock;

        internal ChatConnection(object eventSender, SessionState session, LobbyRoomState roomState,
            ChatChannel channel, Stopwatch clock, Func<ChatCallback> createCallback)
        {
            _eventSender = eventSender;
            _session = session;
            _roomState = roomState;
            _createCallback = createCallback;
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
            bool hasChatRoom = _roomState.CurrentRoom != null && IsSubscribed;

            if (hasChatRoom && _channel.IsAvailable)
            {
                ChatMessageSubmission request = new ChatMessageSubmission
                {
                    ClientMessageId = Guid.NewGuid(),
                    RoomId = _roomState.CurrentRoom.RoomId,
                    Text = messageText
                };

                void Send()
                {
                    _channel.SendMessage(_session.SessionToken, request);
                }

                wasSent = ConnectionSender.TrySend(Send, "enviar un mensaje de chat", Close);
            }

            return wasSent;
        }

        internal void NotifySubscriptionResult(ChatCallback callback, OperationResult result)
        {
            if (IsCurrentCallback(callback))
            {
                result = OperationResultNormalizer.Normalize(result, ErrorMessageHelper.UnexpectedErrorKey);
                IsSubscribed = result.IsSuccess;
                SubscriptionUntil = null;

                if (IsSubscribed)
                {
                    RecoveryAttempts = 0;
                }

                ChatAvailabilityChanged?.Invoke(_eventSender, EventArgs.Empty);

                if (!result.IsSuccess)
                {
                    Close();
                    ChatErrorReceived?.Invoke(_eventSender, new ServerEventArgs<string>(result.ErrorKey));
                }
            }
        }

        internal void NotifySendResult(ChatCallback callback, ChatMessageRejection result)
        {
            if (IsCurrentCallback(callback) && result != null)
            {
                result = OperationResultNormalizer.Normalize(result, ErrorMessageHelper.UnexpectedErrorKey);
                string errorKey = result.ErrorKey;

                if (result.IsSuccess)
                {
                    errorKey = ErrorMessageHelper.UnexpectedErrorKey;
                }

                ChatErrorReceived?.Invoke(_eventSender, new ServerEventArgs<string>(errorKey));
            }
        }

        internal void NotifyMessageReceived(ChatCallback callback, ChatMessage message)
        {
            if (IsCurrentCallback(callback) && message != null)
            {
                if (message.RoomId == _roomState.CurrentRoom.RoomId)
                {
                    ChatMessageReceived?.Invoke(_eventSender, new ServerEventArgs<ChatMessage>(message));
                }
            }
        }

        internal void Retry()
        {
            if (CanOpenRoomChat())
            {
                RecoveryAttempts = 0;
            }
        }

        internal void Open(int replyMilliseconds)
        {
            void OpenChannel()
            {
                _channel.Open(_createCallback());
            }

            void Subscribe()
            {
                _channel.Subscribe(_session.SessionToken);
            }

            bool SendSubscription()
            {
                return ConnectionTimeouts.Send(_channel.Channel, Subscribe);
            }

            if (CanOpenRoomChat())
            {
                bool wasOpened = ConnectionSender.TrySend(OpenChannel, "abrir el canal de chat", Close);
                if (!wasOpened && _channel.IsAvailable)
                {
                    _channel.Abort();
                }
                if (wasOpened)
                {
                    SubscriptionUntil = _clock.ElapsedMilliseconds + replyMilliseconds;
                    if (!ConnectionSender.TrySendWithResult(SendSubscription, "suscribirse al chat", Close))
                    {
                        SubscriptionUntil = null;
                        _channel.Abort();
                    }
                }
            }
        }

        internal void Close()
        {
            IsSubscribed = false;
            SubscriptionUntil = null;
            _channel.Abort();
            ChatAvailabilityChanged?.Invoke(_eventSender, EventArgs.Empty);
        }

        internal void ResetRecovery()
        {
            RecoveryAttempts = 0;
            SubscriptionUntil = null;
        }

        private bool CanOpenRoomChat()
        {
            bool hasDisconnectedChannel = !_channel.IsAvailable && _session.HasRegisteredSession;

            return hasDisconnectedChannel && _roomState.CurrentRoom != null;
        }

        private bool IsCurrentCallback(ChatCallback callback)
        {
            bool isCurrentCallback = ReferenceEquals(callback, _channel.Callback) && _channel.IsAvailable;
            bool hasCurrentRoom = isCurrentCallback && _roomState.CurrentRoom != null;

            return hasCurrentRoom;
        }
    }
}