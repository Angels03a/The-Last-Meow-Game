using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Sessions;

namespace TLMG.Services.Chat
{
    public sealed class ChatService
    {
        private const ChatMessageScope PersistedChatScope = ChatMessageScope.Lobby;

        private static readonly ILog _log = LogManager.GetLogger(typeof(ChatService));

        private readonly IChatRegistry _sessionRegistry;
        private readonly IChatMessageRepository _chatMessageRepository;
        private readonly ISessionAuthorizer _sessionAuthorizer;

        public ChatService(
            IChatRegistry sessionRegistry,
            IChatMessageRepository chatMessageRepository,
            ISessionAuthorizer sessionAuthorizer)
        {
            _sessionRegistry = sessionRegistry;
            _chatMessageRepository = chatMessageRepository;
            _sessionAuthorizer = sessionAuthorizer;
        }

        public void RemoveChatChannel(string channelId)
        {
            _sessionRegistry.RemoveChatChannel(channelId);
        }

        public ResultWithNotification<OperationResult> SubscribeToChat(
            SessionChannelCaller caller, IChatManagerCallback callback)
        {
            OperationResult result = AuthorizeChat(caller);

            if (result.IsSuccess)
            {
                result = NormalizeResult(_sessionRegistry.SubscribeToChat(caller, callback));
            }

            if (!result.IsSuccess)
            {
                _log.WarnFormat("Se rechazó una operación de chat: {0}.", result.ErrorKey);
            }

            ResultWithNotification<OperationResult> subscriptionResult =
                new ResultWithNotification<OperationResult>(result);

            return subscriptionResult;
        }

        public ResultWithNotification<ChatMessageRejection> SendChatMessage(
            SessionChannelCaller caller, ChatMessageSubmission sendChatMessageRequest)
        {
            ChatSubmission submission = CreateSubmission(sendChatMessageRequest);
            OperationResult result = AuthorizeChat(caller);
            ChatDelivery chatDelivery = null;

            if (result.IsSuccess)
            {
                result = NormalizeResult(_sessionRegistry.AcceptChatMessage(caller, submission, out chatDelivery));
            }

            if (result.IsSuccess && chatDelivery == null)
            {
                result.IsSuccess = false;
                result.ErrorKey = ErrorKeys.Common.Unexpected;
            }

            ResultWithNotification<ChatMessageRejection> messageResult =
                CreateMessageResult(result, submission.ClientMessageId, chatDelivery);

            return messageResult;
        }

        private OperationResult AuthorizeChat(SessionChannelCaller caller)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.InvalidSession };

            if (caller != null)
            {
                SessionAuthorization authorization = _sessionAuthorizer.Authorize(
                    caller.SessionToken, SystemPermission.UseChat);

                if (authorization != null)
                {
                    result.IsSuccess = authorization.Status == AuthorizationStatus.Granted;
                    result.ErrorKey = authorization.ErrorKey;
                }
            }

            result = NormalizeResult(result);

            return result;
        }

        private static OperationResult NormalizeResult(OperationResult result)
        {
            OperationResult normalizedResult = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };

            if (result != null)
            {
                normalizedResult.IsSuccess = result.IsSuccess;

                if (result.IsSuccess)
                {
                    normalizedResult.ErrorKey = string.Empty;
                }
                else if (!string.IsNullOrWhiteSpace(result.ErrorKey))
                {
                    normalizedResult.ErrorKey = result.ErrorKey;
                }
            }

            return normalizedResult;
        }

        private static ChatSubmission CreateSubmission(ChatMessageSubmission request)
        {
            ChatSubmission submission = new ChatSubmission
            {
                RoomId = LobbyMembershipChange.NoRoomId,
                ClientMessageId = Guid.Empty
            };
            string text = null;

            if (request != null)
            {
                submission.RoomId = request.RoomId;
                submission.ClientMessageId = request.ClientMessageId;
                text = request.Text;
            }

            string normalizedText;
            string validationErrorKey;
            submission.IsTextValid = ChatValidator.TryValidateText(text, out normalizedText, out validationErrorKey);
            submission.Text = normalizedText;
            submission.ValidationErrorKey = validationErrorKey;

            return submission;
        }

        private ResultWithNotification<ChatMessageRejection> CreateMessageResult(
            OperationResult result, Guid clientMessageId, ChatDelivery chatDelivery)
        {
            ResultWithNotification<ChatMessageRejection> messageResult;

            if (result.IsSuccess)
            {
                messageResult = new ResultWithNotification<ChatMessageRejection>(null, CreateChatActions(chatDelivery));
            }
            else
            {
                _log.WarnFormat("Se rechazó una operación de chat: {0}.", result.ErrorKey);
                messageResult = new ResultWithNotification<ChatMessageRejection>(new ChatMessageRejection
                {
                    ClientMessageId = clientMessageId,
                    ErrorKey = result.ErrorKey
                });
            }

            return messageResult;
        }

        private static List<Action> CreateDeliveryNotifications(ChatDelivery chatDelivery)
        {
            List<Action> notifications = new List<Action>();

            foreach (IChatManagerCallback recipient in chatDelivery.Recipients)
            {
                ChatMessage chatMessage = new ChatMessage
                {
                    RoomId = chatDelivery.RoomId,
                    ClientMessageId = chatDelivery.ClientMessageId,
                    SenderUserId = chatDelivery.Sender.UserId,
                    SenderNickname = chatDelivery.Sender.Nickname,
                    Text = chatDelivery.Text,
                    SentAtUtc = chatDelivery.SentAtUtc
                };
                ChatMessageNotification notification = new ChatMessageNotification(recipient, chatMessage);
                notifications.Add(notification.Send);
            }

            return notifications;
        }

        private static ChatMessageRecord CreateChatMessageRecord(ChatDelivery chatDelivery)
        {
            ChatMessageRecord chatMessageRecord = new ChatMessageRecord
            {
                UserId = chatDelivery.Sender.UserId,
                Scope = PersistedChatScope,
                RoomNumber = chatDelivery.RoomId,
                Text = chatDelivery.Text,
                SentAtUtc = chatDelivery.SentAtUtc
            };

            return chatMessageRecord;
        }

        private IReadOnlyList<Action> CreateChatActions(ChatDelivery chatDelivery)
        {
            List<Action> chatActions = CreateDeliveryNotifications(chatDelivery);
            ChatMessageSave chatMessageSave = new ChatMessageSave(this, CreateChatMessageRecord(chatDelivery));

            chatActions.Add(chatMessageSave.Save);

            IReadOnlyList<Action> readOnlyChatActions = chatActions.AsReadOnly();

            return readOnlyChatActions;
        }

        private void SaveChatMessage(ChatMessageRecord chatMessageRecord)
        {
            ChatMessageSaveStatus chatMessageSaveStatus = _chatMessageRepository.SaveChatMessage(chatMessageRecord);

            if (chatMessageSaveStatus != ChatMessageSaveStatus.Saved)
            {
                _log.WarnFormat(
                    "No se conservó un mensaje de chat del jugador {0}: {1}.",
                    chatMessageRecord.UserId,
                    chatMessageSaveStatus);
            }
        }

        private sealed class ChatMessageNotification
        {
            private readonly IChatManagerCallback _recipient;
            private readonly ChatMessage _chatMessage;

            public ChatMessageNotification(IChatManagerCallback recipient, ChatMessage chatMessage)
            {
                _recipient = recipient;
                _chatMessage = chatMessage;
            }

            public void Send()
            {
                _recipient.OnChatMessageReceived(_chatMessage);
            }
        }

        private sealed class ChatMessageSave
        {
            private readonly ChatService _chatService;
            private readonly ChatMessageRecord _chatMessageRecord;

            public ChatMessageSave(ChatService chatService, ChatMessageRecord chatMessageRecord)
            {
                _chatService = chatService;
                _chatMessageRecord = chatMessageRecord;
            }

            public void Save()
            {
                _chatService.SaveChatMessage(_chatMessageRecord);
            }
        }
    }
}