using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryChannelIdentityTests
    {
        private const int MinimumPlayerCount = 3;
        private const int FirstPlayerIndex = 0;
        private const int SecondPlayerIndex = 1;
        private const int ThirdPlayerIndex = 2;
        private const int OutsiderUserId = 99;
        private const int UnknownRoomId = 9999;
        private const string ChatChannelPrefix = "chat";
        private const string SharedChannelId = "shared";
        private const string ReplacementChatChannelId = "chat-replacement";
        private const string UnknownToken = "unknown-token";
        private const string ChatText = "hello";
        private const int ExpectedRecipientCount = 2;

        [Fact]
        public void SubscribeToChat_WithRoomMember_AcceptsAndRegistersTheChannel()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);

            OperationResult result = scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub());

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.True(SendChat(scenario, caller, out ChatDelivery delivery).IsSuccess);
            Assert.NotNull(delivery);
        }

        [Fact]
        public void SubscribeToChat_WithNullCallback_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);

            OperationResult result = scenario.Registry.SubscribeToChat(caller, null);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Equal(ErrorKeys.Lobby.ChatNotSubscribed, SendChat(scenario, caller, out _).ErrorKey);
        }

        [Fact]
        public void SubscribeToChat_WithoutRoom_RejectsWithNotInRoom()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OutsiderUserId, "Outsider"),
                out string outsiderToken, out _));
            SessionChannelCaller caller = new SessionChannelCaller(outsiderToken, ChatChannelPrefix + OutsiderUserId);

            OperationResult result = scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub());

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, result.ErrorKey);
        }

        [Fact]
        public void SubscribeToChat_WithChannelOfAnotherPlayer_RejectsAndKeepsTheOwnerSubscription()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller owner = SharedChannelCallerOf(scenario, FirstPlayerIndex);
            SessionChannelCaller intruder = SharedChannelCallerOf(scenario, SecondPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(owner, new ChatCallbackStub()).IsSuccess);

            OperationResult result = scenario.Registry.SubscribeToChat(intruder, new ChatCallbackStub());

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.True(SendChat(scenario, owner, out _).IsSuccess);
        }

        [Fact]
        public void AcceptChatMessage_WithoutSubscription_RejectsWithChatNotSubscribed()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);

            OperationResult result = SendChat(scenario, caller, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatNotSubscribed, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(UnknownToken)]
        public void AcceptChatMessage_WithInvalidToken_RejectsWithInvalidSession(string sessionToken)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller subscribed = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(subscribed, new ChatCallbackStub()).IsSuccess);
            SessionChannelCaller caller = new SessionChannelCaller(sessionToken, subscribed.ChannelId);

            OperationResult result = SendChat(scenario, caller, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Fact]
        public void AcceptChatMessage_WithChannelOfAnotherPlayer_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller owner = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(owner, new ChatCallbackStub()).IsSuccess);
            SessionChannelCaller intruder = new SessionChannelCaller(
                scenario.TokenOf(scenario.UserIds[SecondPlayerIndex]), owner.ChannelId);

            OperationResult result = SendChat(scenario, intruder, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Fact]
        public void AcceptChatMessage_WithAnotherChannelThanSubscribed_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller subscribed = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(subscribed, new ChatCallbackStub()).IsSuccess);
            SessionChannelCaller other = new SessionChannelCaller(subscribed.SessionToken, ReplacementChatChannelId);

            OperationResult result = SendChat(scenario, other, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Fact]
        public void AcceptChatMessage_ToAnotherRoom_RejectsWithNotInRoom()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub()).IsSuccess);
            ChatSubmission submission = new ChatSubmission
            {
                RoomId = UnknownRoomId,
                ClientMessageId = Guid.NewGuid(),
                Text = ChatText,
                IsTextValid = true,
                ValidationErrorKey = string.Empty
            };

            OperationResult result = scenario.Registry.AcceptChatMessage(caller, submission, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Fact]
        public void AcceptChatMessage_WithInvalidText_ReturnsTheValidationErrorWithoutDelivery()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub()).IsSuccess);
            ChatSubmission submission = new ChatSubmission
            {
                RoomId = scenario.RoomId,
                ClientMessageId = Guid.NewGuid(),
                Text = ChatText,
                IsTextValid = false,
                ValidationErrorKey = ErrorKeys.Lobby.ChatEmpty
            };

            OperationResult result = scenario.Registry.AcceptChatMessage(caller, submission, out ChatDelivery delivery);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatEmpty, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Fact]
        public void AcceptChatMessage_WhenAccepted_ReachesOnlySubscribedRoomMembers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            ChatCallbackStub senderCallback = new ChatCallbackStub();
            ChatCallbackStub otherCallback = new ChatCallbackStub();
            SessionChannelCaller sender = ChatCallerOf(scenario, FirstPlayerIndex);
            SessionChannelCaller other = ChatCallerOf(scenario, SecondPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(sender, senderCallback).IsSuccess);
            Assert.True(scenario.Registry.SubscribeToChat(other, otherCallback).IsSuccess);

            OperationResult result = SendChat(scenario, sender, out ChatDelivery delivery);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(scenario.UserIds[FirstPlayerIndex], delivery.Sender.UserId);
            Assert.Equal(ExpectedRecipientCount, delivery.Recipients.Count);
            Assert.Contains(senderCallback, delivery.Recipients);
            Assert.Contains(otherCallback, delivery.Recipients);
        }

        [Fact]
        public void SubscribeToChat_WithReplacementChannel_InvalidatesTheOldChannelAndKeepsTheNewOne()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller original = ChatCallerOf(scenario, FirstPlayerIndex);
            SessionChannelCaller replacement = new SessionChannelCaller(
                original.SessionToken, ReplacementChatChannelId);
            Assert.True(scenario.Registry.SubscribeToChat(original, new ChatCallbackStub()).IsSuccess);
            Assert.True(scenario.Registry.SubscribeToChat(replacement, new ChatCallbackStub()).IsSuccess);

            OperationResult oldChannelResult = SendChat(scenario, original, out _);
            Assert.False(oldChannelResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, oldChannelResult.ErrorKey);
            scenario.Registry.RemoveChatChannel(original.ChannelId);
            Assert.True(SendChat(scenario, replacement, out _).IsSuccess);

            scenario.Registry.RemoveChatChannel(replacement.ChannelId);
            OperationResult removedChannelResult = SendChat(scenario, replacement, out _);
            Assert.False(removedChannelResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatNotSubscribed, removedChannelResult.ErrorKey);
        }

        [Fact]
        public void LeaveRoom_AfterSubscribingToChat_RemovesTheChatChannel()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub()).IsSuccess);

            scenario.Registry.LeaveRoom(caller.SessionToken, out _);

            OperationResult sendResult = SendChat(scenario, caller, out _);
            OperationResult subscriptionResult =
                scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub());
            Assert.False(sendResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatNotSubscribed, sendResult.ErrorKey);
            Assert.False(subscriptionResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, subscriptionResult.ErrorKey);
        }

        [Fact]
        public void EndSession_AfterSubscribingToChat_RejectsFurtherMessagesAsInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub()).IsSuccess);

            scenario.Registry.EndSession(caller.SessionToken, out _);

            OperationResult result = SendChat(scenario, caller, out ChatDelivery delivery);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(delivery);
        }

        [Theory]
        [InlineData(CallerShape.OwnChannel)]
        [InlineData(CallerShape.UnknownToken)]
        [InlineData(CallerShape.NullToken)]
        [InlineData(CallerShape.EmptyToken)]
        [InlineData(CallerShape.NullChannel)]
        [InlineData(CallerShape.EmptyChannel)]
        [InlineData(CallerShape.ChannelOwnedByAnotherPlayer)]
        public void SubscribeToChatAndToMatch_WithTheSameCallerShape_ReachTheSameVerdict(CallerShape shape)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            int ownUserId = scenario.UserIds[FirstPlayerIndex];
            int otherUserId = scenario.UserIds[SecondPlayerIndex];
            SessionChannelCaller otherCaller = SharedChannelCallerOf(scenario, SecondPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(otherCaller, new ChatCallbackStub()).IsSuccess);
            Assert.True(scenario.Registry.SubscribeToMatch(
                otherCaller, scenario.MatchId, scenario.CallbackOf(otherUserId)).IsSuccess);
            SessionChannelCaller caller = BuildCaller(scenario, ownUserId, shape);
            bool isSuccessExpected = shape == CallerShape.OwnChannel;
            OperationResult chatResult = scenario.Registry.SubscribeToChat(caller, new ChatCallbackStub());
            MatchDelivery matchResult = scenario.Registry.SubscribeToMatch(
                caller, scenario.MatchId, scenario.CallbackOf(ownUserId));

            Assert.Equal(isSuccessExpected, chatResult.IsSuccess);
            Assert.Equal(isSuccessExpected, matchResult.IsSuccess);

            if (isSuccessExpected)
            {
                Assert.Equal(string.Empty, chatResult.ErrorKey);
                Assert.True(matchResult.IsSuccess);
                Assert.Null(matchResult.ErrorKey);
            }
            else
            {
                Assert.Equal(ErrorKeys.Common.InvalidSession, chatResult.ErrorKey);
                Assert.Equal(ErrorKeys.Common.InvalidSession, matchResult.ErrorKey);
            }
        }

        [Fact]
        public void ChatAndMatchChannels_OfTheSameSession_AreIndependent()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            int userId = scenario.UserIds[FirstPlayerIndex];
            SessionChannelCaller chatCaller = ChatCallerOf(scenario, FirstPlayerIndex);
            Assert.True(scenario.Registry.SubscribeToChat(chatCaller, new ChatCallbackStub()).IsSuccess);
            Assert.Equal(MatchErrorKeys.NotSubscribed, scenario.Place(userId, MatchCardKind.Safe).ErrorKey);
            scenario.SubscribeAll();

            Assert.True(scenario.CloseMatchChannelOf(userId));
            Assert.True(SendChat(scenario, chatCaller, out _).IsSuccess);
            Assert.Equal(MatchErrorKeys.NotSubscribed, scenario.Place(userId, MatchCardKind.Safe).ErrorKey);

            Assert.True(scenario.Subscribe(userId).IsSuccess);
            Assert.True(scenario.Place(userId, MatchCardKind.Safe).IsSuccess);

            scenario.Registry.RemoveChatChannel(chatCaller.ChannelId);
            OperationResult result = SendChat(scenario, chatCaller, out _);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.ChatNotSubscribed, result.ErrorKey);
            Assert.True(scenario.Place(scenario.UserIds[SecondPlayerIndex], MatchCardKind.Safe).IsSuccess);
            Assert.True(scenario.Place(scenario.UserIds[ThirdPlayerIndex], MatchCardKind.Safe).IsSuccess);
            Assert.True(scenario.Place(userId, MatchCardKind.Safe).IsSuccess);
        }

        private static SessionChannelCaller ChatCallerOf(MatchPlayScenario scenario, int playerIndex)
        {
            int userId = scenario.UserIds[playerIndex];
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.TokenOf(userId), ChatChannelPrefix + userId);

            return caller;
        }

        private static SessionChannelCaller SharedChannelCallerOf(MatchPlayScenario scenario, int playerIndex)
        {
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.TokenOf(scenario.UserIds[playerIndex]), SharedChannelId);

            return caller;
        }

        private static SessionChannelCaller BuildCaller(MatchPlayScenario scenario, int userId, CallerShape shape)
        {
            string token = scenario.TokenOf(userId);
            string channelId = "own-" + userId;

            if (shape == CallerShape.UnknownToken)
            {
                token = UnknownToken;
            }
            else if (shape == CallerShape.NullToken)
            {
                token = null;
            }
            else if (shape == CallerShape.EmptyToken)
            {
                token = string.Empty;
            }
            else if (shape == CallerShape.NullChannel)
            {
                channelId = null;
            }
            else if (shape == CallerShape.EmptyChannel)
            {
                channelId = string.Empty;
            }
            else if (shape == CallerShape.ChannelOwnedByAnotherPlayer)
            {
                channelId = SharedChannelId;
            }

            SessionChannelCaller caller = new SessionChannelCaller(token, channelId);

            return caller;
        }

        private static OperationResult SendChat(
            MatchPlayScenario scenario, SessionChannelCaller caller, out ChatDelivery delivery)
        {
            ChatSubmission submission = new ChatSubmission
            {
                RoomId = scenario.RoomId,
                ClientMessageId = Guid.NewGuid(),
                Text = ChatText,
                IsTextValid = true,
                ValidationErrorKey = string.Empty
            };
            OperationResult result = scenario.Registry.AcceptChatMessage(caller, submission, out delivery);

            return result;
        }

        private sealed class ChatCallbackStub : IChatManagerCallback
        {
            public void SubscribeToChatResult(OperationResult operationSubscribeToChatResult)
            {
            }

            public void SendChatMessageResult(ChatMessageRejection operationSendChatMessageResult)
            {
            }

            public void OnChatMessageReceived(ChatMessage chatMessage)
            {
            }

            public void ChatHeartbeatEcho(int sequence, OperationResult heartbeatResult)
            {
            }
        }

        public enum CallerShape
        {
            OwnChannel,
            UnknownToken,
            NullToken,
            EmptyToken,
            NullChannel,
            EmptyChannel,
            ChannelOwnedByAnotherPlayer
        }
    }
}