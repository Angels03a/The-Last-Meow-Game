using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Chat;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class ChatServiceTests
    {
        private const int CreatorUserId = 1;
        private const int FirstGuestUserId = 2;
        private const int SecondGuestUserId = 3;
        private const int RateLimitMilliseconds = 1000;
        private const int BoundaryStepMilliseconds = 1;
        private const int UnknownRoomOffset = 100;
        private const string CreatorNickname = "Creator";
        private const string ChatText = "Hello, cats";
        private const int ExpectedSavedMessageCount = 2;
        private const int LonelyUserId = 9;
        private const int MaximumChatLength = 160;
        private const int ChatLengthAboveMaximum = MaximumChatLength + 1;
        private static readonly Guid _clientMessageId = new Guid("11111111-2222-3333-4444-555555555555");

        private readonly ManualUtcClock _clock = new ManualUtcClock();
        private readonly LobbyScenario _lobby;
        private readonly ChatRepositoryDouble _repository = new ChatRepositoryDouble();
        private readonly ChatCallbackDouble _creatorCallback = new ChatCallbackDouble();
        private readonly ChatCallbackDouble _firstGuestCallback = new ChatCallbackDouble();
        private readonly ChatCallbackDouble _secondGuestCallback = new ChatCallbackDouble();
        private readonly Dictionary<int, string> _tokensByUserId = new Dictionary<int, string>();

        public ChatServiceTests()
        {
            _lobby = new LobbyScenario(new SessionRegistry(_clock.ReadUtcNow));
            _tokensByUserId[CreatorUserId] = _lobby.CreatorToken;
            _tokensByUserId[FirstGuestUserId] =
                _lobby.AddPlayer(FirstGuestUserId, "lobby2", null);
            _tokensByUserId[SecondGuestUserId] =
                _lobby.AddPlayer(SecondGuestUserId, "lobby3", null);
        }

        [Fact]
        public void SendChatMessage_AfterChannelReplacement_UsesOriginalDeadline()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            SessionChannelCaller caller = ChatCallerOf(CreatorUserId);
            ExecuteDeferredActions(service.SendChatMessage(caller, CreateRequest(_lobby.RoomId, ChatText)));
            service.RemoveChatChannel(caller.ChannelId);
            service.SubscribeToChat(caller, _creatorCallback);

            _clock.Advance(TimeSpan.FromMilliseconds(RateLimitMilliseconds - BoundaryStepMilliseconds));
            ChatMessageRejection early =
                service.SendChatMessage(caller, CreateRequest(_lobby.RoomId, ChatText)).OperationResult;
            _clock.Advance(TimeSpan.FromMilliseconds(BoundaryStepMilliseconds));
            ResultWithNotification<ChatMessageRejection> onTime =
                service.SendChatMessage(caller, CreateRequest(_lobby.RoomId, ChatText));

            Assert.NotNull(early);
            Assert.False(early.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatRateLimit, early.ErrorKey);
            Assert.Null(onTime.OperationResult);
            ExecuteDeferredActions(onTime);
            Assert.Equal(ExpectedSavedMessageCount, _repository.SavedRecords.Count);
        }

        [Fact]
        public void SubscribeToChat_WithRoomMember_ReturnsSuccessWithoutNotifications()
        {
            ChatService service = CreateService();

            ResultWithNotification<OperationResult> result =
                service.SubscribeToChat(ChatCallerOf(CreatorUserId), _creatorCallback);

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
        }

        [Fact]
        public void SubscribeToChat_WithUnknownSession_RejectsWithInvalidSession()
        {
            ChatService service = CreateService();

            ResultWithNotification<OperationResult> result =
                service.SubscribeToChat(new SessionChannelCaller("unknown-token", "chat-unknown"), _creatorCallback);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
        }

        [Fact]
        public void SubscribeToChat_WithPlayerOutsideAnyRoom_RejectsWithNotInRoom()
        {
            ChatService service = CreateService();
            Assert.True(_lobby.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(LonelyUserId, "Lonely"),
                out string lonelyToken, out SessionEnd replaced));

            ResultWithNotification<OperationResult> result =
                service.SubscribeToChat(new SessionChannelCaller(lonelyToken, "chat9"), _creatorCallback);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, result.OperationResult.ErrorKey);
        }

        [Fact]
        public void SendChatMessage_WithValidText_ReturnsNoResponseAndDoesNothingUntilTheActionsRun()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));

            Assert.Null(result.OperationResult);
            Assert.NotEmpty(result.Notifications);
            Assert.Empty(_creatorCallback.ReceivedMessages);
            Assert.Empty(_firstGuestCallback.ReceivedMessages);
            Assert.Empty(_repository.SavedRecords);
        }

        [Fact]
        public void SendChatMessage_WithValidText_DeliversTheMessageWithTheSenderIdentityToEverySubscribedMember()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            DateTime beforeUtc = _clock.ReadUtcNow();

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(result);

            DateTime afterUtc = _clock.ReadUtcNow();
            AssertDeliveredMessage(_creatorCallback, beforeUtc, afterUtc);
            AssertDeliveredMessage(_firstGuestCallback, beforeUtc, afterUtc);
            AssertDeliveredMessage(_secondGuestCallback, beforeUtc, afterUtc);
        }

        [Fact]
        public void SendChatMessage_WhenAMemberHasNotSubscribed_DoesNotDeliverToThatMember()
        {
            ChatService service = CreateService();
            service.SubscribeToChat(ChatCallerOf(CreatorUserId), _creatorCallback);
            service.SubscribeToChat(ChatCallerOf(FirstGuestUserId), _firstGuestCallback);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(result);

            Assert.Single(_creatorCallback.ReceivedMessages);
            Assert.Single(_firstGuestCallback.ReceivedMessages);
            Assert.Empty(_secondGuestCallback.ReceivedMessages);
        }

        [Fact]
        public void SendChatMessage_WithValidText_SavesTheMessageAsALobbyRecordOfTheSender()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(result);

            ChatMessageRecord record = Assert.Single(_repository.SavedRecords);
            Assert.Equal(CreatorUserId, record.UserId);
            Assert.Equal(ChatMessageScope.Lobby, record.Scope);
            Assert.Equal(_lobby.RoomId, record.RoomNumber);
            Assert.False(record.GameId.HasValue);
            Assert.Equal(ChatText, record.Text);
            Assert.Equal(Assert.Single(_creatorCallback.ReceivedMessages).SentAtUtc, record.SentAtUtc);
        }

        [Fact]
        public void SendChatMessage_WithSpacesAroundTheText_DeliversAndSavesTheTrimmedText()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, "   " + ChatText + "  "));
            ExecuteDeferredActions(result);

            Assert.Equal(ChatText, Assert.Single(_firstGuestCallback.ReceivedMessages).Text);
            Assert.Equal(ChatText, Assert.Single(_repository.SavedRecords).Text);
        }

        [Fact]
        public void SendChatMessage_WhenSavingFails_StillDeliversTheMessageToTheRoom()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            _repository.SaveStatus = ChatMessageSaveStatus.DataFailure;

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(result);

            Assert.Single(_repository.SavedRecords);
            Assert.Single(_creatorCallback.ReceivedMessages);
            Assert.Single(_firstGuestCallback.ReceivedMessages);
            Assert.Single(_secondGuestCallback.ReceivedMessages);
        }

        [Theory]
        [InlineData(null, ErrorKeys.Lobby.ChatEmpty)]
        [InlineData("", ErrorKeys.Lobby.ChatEmpty)]
        [InlineData("     ", ErrorKeys.Lobby.ChatEmpty)]
        [InlineData("hello!", ErrorKeys.Lobby.ChatCharacters)]
        public void SendChatMessage_WithInvalidText_RejectsWithTheTextErrorAndNothingIsDeliveredOrSaved(
            string text,
            string expectedErrorKey)
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, text));

            AssertRejectedWithoutSideEffects(result, expectedErrorKey);
        }

        [Fact]
        public void SendChatMessage_WithTextAboveTheMaximumLength_RejectsWithChatTooLong()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            string tooLongText = new string('a', ChatLengthAboveMaximum);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, tooLongText));

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Lobby.ChatTooLong);
        }

        [Fact]
        public void SendChatMessage_WithTextOfTheMaximumLength_IsAccepted()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            string maximumText = new string('a', MaximumChatLength);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, maximumText));
            ExecuteDeferredActions(result);

            Assert.Null(result.OperationResult);
            Assert.Equal(maximumText, Assert.Single(_repository.SavedRecords).Text);
        }

        [Fact]
        public void SendChatMessage_WithNullRequest_RejectsBecauseTheMembershipIsCheckedBeforeTheText()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result =
                service.SendChatMessage(ChatCallerOf(CreatorUserId), null);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, result.OperationResult.ErrorKey);
            Assert.Equal(Guid.Empty, result.OperationResult.ClientMessageId);
            Assert.Empty(result.Notifications);
            Assert.Empty(_repository.SavedRecords);
        }

        [Fact]
        public void SendChatMessage_WithUnknownSession_RejectsWithInvalidSession()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                new SessionChannelCaller("unknown-token", "chat-unknown"), CreateRequest(_lobby.RoomId, ChatText));

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Common.InvalidSession);
        }

        [Fact]
        public void SendChatMessage_BeforeSubscribingToChat_RejectsWithChatNotSubscribed()
        {
            ChatService service = CreateService();

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Lobby.ChatNotSubscribed);
        }

        [Fact]
        public void SendChatMessage_ToAnotherRoom_RejectsWithNotInRoom()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);

            ResultWithNotification<ChatMessageRejection> result = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId + UnknownRoomOffset, ChatText));

            AssertRejectedWithoutSideEffects(result, ErrorKeys.Lobby.NotInRoom);
        }

        [Fact]
        public void SendChatMessage_WithAChannelThatWasReplaced_RejectsAndOnlyTheNewChannelReceivesLaterMessages()
        {
            ChatService service = CreateService();
            ChatCallbackDouble replacementCallback = new ChatCallbackDouble();
            SessionChannelCaller replacedCaller = new SessionChannelCaller(_tokensByUserId[CreatorUserId], "chat-old");
            SessionChannelCaller replacementCaller =
                new SessionChannelCaller(_tokensByUserId[CreatorUserId], "chat-new");
            service.SubscribeToChat(replacedCaller, _creatorCallback);
            service.SubscribeToChat(replacementCaller, replacementCallback);

            ResultWithNotification<ChatMessageRejection> rejected = service.SendChatMessage(
                replacedCaller, CreateRequest(_lobby.RoomId, ChatText));
            ResultWithNotification<ChatMessageRejection> accepted = service.SendChatMessage(
                replacementCaller, CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(rejected);
            ExecuteDeferredActions(accepted);

            Assert.NotNull(rejected.OperationResult);
            Assert.False(rejected.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, rejected.OperationResult.ErrorKey);
            Assert.Empty(_creatorCallback.ReceivedMessages);
            Assert.Single(replacementCallback.ReceivedMessages);
            Assert.Single(_repository.SavedRecords);
        }

        [Fact]
        public void SendChatMessage_WhenThePlayerSendsTwiceInARow_RejectsTheSecondWithChatRateLimit()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            ResultWithNotification<ChatMessageRejection> first = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(first);

            ResultWithNotification<ChatMessageRejection> second = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(second);

            Assert.Null(first.OperationResult);
            Assert.False(second.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatRateLimit, second.OperationResult.ErrorKey);
            Assert.Equal(_clientMessageId, second.OperationResult.ClientMessageId);
            Assert.Single(_firstGuestCallback.ReceivedMessages);
            Assert.Single(_repository.SavedRecords);
        }

        [Fact]
        public void SendChatMessage_WhenAnotherPlayerSendsRightAfter_IsNotAffectedByTheFirstPlayerLimit()
        {
            ChatService service = CreateService();
            SubscribeRoomToChat(service);
            ResultWithNotification<ChatMessageRejection> first = service.SendChatMessage(
                ChatCallerOf(CreatorUserId), CreateRequest(_lobby.RoomId, ChatText));
            ExecuteDeferredActions(first);

            ResultWithNotification<ChatMessageRejection> second = service.SendChatMessage(
                ChatCallerOf(FirstGuestUserId), CreateRequest(_lobby.RoomId, "Meow"));
            ExecuteDeferredActions(second);

            Assert.Null(second.OperationResult);
            Assert.Equal(ExpectedSavedMessageCount, _repository.SavedRecords.Count);
            Assert.Equal(FirstGuestUserId, _repository.SavedRecords[1].UserId);
            Assert.Equal("Meow", _secondGuestCallback.ReceivedMessages[1].Text);
        }

        private ChatService CreateService()
        {
            return new ChatService(_lobby.Registry, _repository, _lobby.Registry);
        }

        private SessionChannelCaller ChatCallerOf(int userId)
        {
            return new SessionChannelCaller(_tokensByUserId[userId], "chat" + userId);
        }

        private void SubscribeRoomToChat(ChatService service)
        {
            service.SubscribeToChat(ChatCallerOf(CreatorUserId), _creatorCallback);
            service.SubscribeToChat(ChatCallerOf(FirstGuestUserId), _firstGuestCallback);
            service.SubscribeToChat(ChatCallerOf(SecondGuestUserId), _secondGuestCallback);
        }

        private static ChatMessageSubmission CreateRequest(int roomId, string text)
        {
            return new ChatMessageSubmission
            {
                ClientMessageId = _clientMessageId,
                RoomId = roomId,
                Text = text
            };
        }

        private static void ExecuteDeferredActions<TypeOfResult>(ResultWithNotification<TypeOfResult> result)
        {
            foreach (Action deferredAction in result.Notifications)
            {
                deferredAction();
            }
        }

        private void AssertDeliveredMessage(ChatCallbackDouble callback, DateTime beforeUtc, DateTime afterUtc)
        {
            ChatMessage message = Assert.Single(callback.ReceivedMessages);
            Assert.Equal(_lobby.RoomId, message.RoomId);
            Assert.Equal(_clientMessageId, message.ClientMessageId);
            Assert.Equal(CreatorUserId, message.SenderUserId);
            Assert.Equal(CreatorNickname, message.SenderNickname);
            Assert.Equal(ChatText, message.Text);
            Assert.InRange(message.SentAtUtc, beforeUtc, afterUtc);
        }

        private void AssertRejectedWithoutSideEffects(
            ResultWithNotification<ChatMessageRejection> result,
            string expectedErrorKey)
        {
            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(expectedErrorKey, result.OperationResult.ErrorKey);
            Assert.Equal(_clientMessageId, result.OperationResult.ClientMessageId);
            Assert.Empty(result.Notifications);
            Assert.Empty(_repository.SavedRecords);
            Assert.Empty(_creatorCallback.ReceivedMessages);
            Assert.Empty(_firstGuestCallback.ReceivedMessages);
            Assert.Empty(_secondGuestCallback.ReceivedMessages);
        }

        private sealed class ChatRepositoryDouble : IChatMessageRepository
        {
            internal ChatMessageSaveStatus SaveStatus { get; set; } = ChatMessageSaveStatus.Saved;

            internal List<ChatMessageRecord> SavedRecords { get; } = new List<ChatMessageRecord>();

            public ChatMessageSaveStatus SaveChatMessage(ChatMessageRecord chatMessageRecord)
            {
                SavedRecords.Add(chatMessageRecord);

                return SaveStatus;
            }
        }

        private sealed class ChatCallbackDouble : IChatManagerCallback
        {
            internal List<ChatMessage> ReceivedMessages { get; } = new List<ChatMessage>();

            public void OnChatMessageReceived(ChatMessage chatMessage)
            {
                ReceivedMessages.Add(chatMessage);
            }

            public void SubscribeToChatResult(OperationResult operationSubscribeToChatResult)
            {
                throw new NotSupportedException("The service does not answer through this callback.");
            }

            public void SendChatMessageResult(ChatMessageRejection operationSendChatMessageResult)
            {
                throw new NotSupportedException("The service does not answer through this callback.");
            }

            public void ChatHeartbeatEcho(int sequence, OperationResult heartbeatResult)
            {
                throw new NotSupportedException("Heartbeats are outside these tests.");
            }
        }
    }
}