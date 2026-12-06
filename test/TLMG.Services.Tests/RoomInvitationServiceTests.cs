using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Friends;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class RoomInvitationServiceTests
    {
        private const int InviterUserId = 1;

        private const int InviteeUserId = 2;

        private const int InviteStepSeconds = 1;
        private const int RenotifyIntervalSeconds = 5;
        private const int ExpectedInvitationCount = 2;
        private const int InviteRepetitions = 10;
        private const int NotAFriendUserId = 99;

        private readonly ManualUtcClock _clock = new ManualUtcClock();

        private readonly FriendsCallbackStub _inviteeCallback = new FriendsCallbackStub();

        private readonly SessionRegistry _registry;

        private readonly RoomInvitationService _service;

        private readonly string _inviterToken;

        private readonly string _inviteeToken;

        public RoomInvitationServiceTests()
        {
            FriendshipRepositoryStub repository = new FriendshipRepositoryStub();
            repository.AddUser(InviterUserId, "Inviter");
            repository.AddUser(InviteeUserId, "Invitee");
            repository.Seed(InviterUserId, InviteeUserId, FriendshipState.Accepted);
            _registry = new SessionRegistry(_clock.ReadUtcNow, count => 0);
            BlockPolicy blockPolicy = new BlockPolicy(new NoBlocksRepository());
            _registry.ConfigureBlockPolicy(blockPolicy);
            _service = new RoomInvitationService(repository, _registry, _registry);
            _inviterToken = StartSession(InviterUserId, "Inviter", new FriendsCallbackStub());
            _inviteeToken = StartSession(InviteeUserId, "Invitee", _inviteeCallback);
            _registry.CreateRoom(new SessionChannelCaller(_inviterToken, "inviter-lobby"), null);
        }

        [Fact]
        public void InviteFriendToRoom_WithGuestSenderWithoutFriendship_ReturnsCannotInvite()
        {
            GuestSessionStart guest = _registry.StartGuestSession();

            ResultWithNotification<OperationResult> result =
                _service.InviteFriendToRoom(guest.SessionToken, InviteeUserId);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.CannotInvite, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
        }

        [Fact]
        public void AcceptRoomInvitation_WithGuestFriend_GrantsRoomEntry()
        {
            GuestSessionStart guest = _registry.StartGuestSession();
            FriendsCallbackStub callback = new FriendsCallbackStub();
            _registry.SubscribeFriendsChannel(
                new SessionChannelCaller(guest.SessionToken, "guest-friends"),
                callback, Array.Empty<int>());
            GuestFriendshipChange change = _registry.CreateGuestFriendRequest(InviterUserId, guest.UserId);
            _registry.AnswerGuestFriendRequest(change.Friendship.FriendshipId, guest.UserId, true);

            ResultWithNotification<OperationResult> invitation =
                _service.InviteFriendToRoom(_inviterToken, guest.UserId);
            FriendsScenario.Deliver(invitation.Notifications);
            RoomInvitation received = Assert.Single(callback.ReceivedInvitations);
            RoomInvitationAdmission accepted =
                _service.AcceptRoomInvitation(guest.SessionToken, received.InvitationId).OperationResult;

            Assert.True(invitation.OperationResult.IsSuccess);
            Assert.True(accepted.IsSuccess);
            LobbyMembershipChange entry = _registry.EnterRoom(
                new SessionChannelCaller(guest.SessionToken, "guest-lobby"), accepted.RoomId, null);
            Assert.Equal(LobbyChangeStatus.Applied, entry.Status);
        }

        [Fact]
        public void InviteFriendToRoom_WhenRecipientBlockedInviter_RejectsWithoutNotification()
        {
            _registry.ConfigureBlockPolicy(new BlockPolicy(new BlockedInviterRepository()));

            ResultWithNotification<OperationResult> result = Invite();

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.CannotInvite, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
            Assert.Empty(_inviteeCallback.ReceivedInvitations);
        }

        [Fact]
        public void AcceptRoomInvitation_WhenRoomBecameIncompatible_RejectsAndConsumesInvitation()
        {
            Invite();
            int invitationId = Assert.Single(_inviteeCallback.ReceivedInvitations).InvitationId;
            _registry.ConfigureBlockPolicy(new BlockPolicy(new BlockedInviterRepository()));

            RoomInvitationAdmission first =
                _service.AcceptRoomInvitation(_inviteeToken, invitationId).OperationResult;
            RoomInvitationAdmission second =
                _service.AcceptRoomInvitation(_inviteeToken, invitationId).OperationResult;

            Assert.False(first.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.CannotJoinRoom, first.ErrorKey);
            Assert.False(second.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.InvitationNotValid, second.ErrorKey);
        }

        [Fact]
        public void InviteFriendToRoom_FirstInvitation_NotifiesTheInviteeOnceWithTheInviterNickname()
        {
            ResultWithNotification<OperationResult> actual = Invite();

            Assert.True(actual.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, actual.OperationResult.ErrorKey);
            RoomInvitation received = Assert.Single(_inviteeCallback.ReceivedInvitations);
            Assert.Equal("Inviter", received.InviterNickname);
        }

        [Fact]
        public void InviteFriendToRoom_RepeatedWhileStillPendingInsideTheInterval_SucceedsWithoutANewNotification()
        {
            Invite();
            _clock.Advance(TimeSpan.FromSeconds(RenotifyIntervalSeconds - 1));

            ResultWithNotification<OperationResult> repeated = Invite();

            Assert.True(repeated.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, repeated.OperationResult.ErrorKey);
            Assert.Single(_inviteeCallback.ReceivedInvitations);
        }

        [Fact]
        public void InviteFriendToRoom_AfterTheInviteeIgnoredOrDeclinedAndTheIntervalPassed_NotifiesAgainWithTheSameId()
        {
            Invite();
            _clock.Advance(TimeSpan.FromSeconds(RenotifyIntervalSeconds));

            ResultWithNotification<OperationResult> second = Invite();

            Assert.True(second.OperationResult.IsSuccess);
            Assert.Equal(ExpectedInvitationCount, _inviteeCallback.ReceivedInvitations.Count);
            Assert.Equal(
                _inviteeCallback.ReceivedInvitations[0].InvitationId,
                _inviteeCallback.ReceivedInvitations[1].InvitationId);
        }

        [Fact]
        public void InviteFriendToRoom_RepeatedEverySecondForTenSeconds_NotifiesOnlyOncePerInterval()
        {
            for (int second = 0; second < InviteRepetitions; second++)
            {
                Invite();
                _clock.Advance(TimeSpan.FromSeconds(InviteStepSeconds));
            }

            Assert.Equal(ExpectedInvitationCount, _inviteeCallback.ReceivedInvitations.Count);
        }

        [Fact]
        public void AcceptRoomInvitation_AfterTheSecondNotification_AuthorizesTheRoomAndConsumesTheInvitation()
        {
            Invite();
            _clock.Advance(TimeSpan.FromSeconds(RenotifyIntervalSeconds));
            Invite();
            int invitationId = _inviteeCallback.ReceivedInvitations[1].InvitationId;

            ResultWithNotification<RoomInvitationAdmission> accepted =
                _service.AcceptRoomInvitation(_inviteeToken, invitationId);
            ResultWithNotification<RoomInvitationAdmission> acceptedAgain =
                _service.AcceptRoomInvitation(_inviteeToken, invitationId);

            Assert.True(accepted.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, accepted.OperationResult.ErrorKey);
            Assert.False(acceptedAgain.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.InvitationNotValid, acceptedAgain.OperationResult.ErrorKey);
        }

        [Fact]
        public void AcceptRoomInvitation_ByAnotherPlayer_IsRejected()
        {
            Invite();
            int invitationId = _inviteeCallback.ReceivedInvitations[0].InvitationId;

            ResultWithNotification<RoomInvitationAdmission> actual =
                _service.AcceptRoomInvitation(_inviterToken, invitationId);

            Assert.False(actual.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.InvitationNotValid, actual.OperationResult.ErrorKey);
        }

        [Fact]
        public void InviteFriendToRoom_AfterTheRoomClosed_RejectsWithoutNotifyingAndTheOldInvitationIsNotValid()
        {
            Invite();
            int invitationId = _inviteeCallback.ReceivedInvitations[0].InvitationId;
            _registry.LeaveRoom(_inviterToken, out IReadOnlyList<MatchViewDelivery> deliveries);
            _clock.Advance(TimeSpan.FromSeconds(RenotifyIntervalSeconds));

            ResultWithNotification<OperationResult> repeated = Invite();
            ResultWithNotification<RoomInvitationAdmission> accepted =
                _service.AcceptRoomInvitation(_inviteeToken, invitationId);

            Assert.False(repeated.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Lobby.NotInRoom, repeated.OperationResult.ErrorKey);
            Assert.Single(_inviteeCallback.ReceivedInvitations);
            Assert.False(accepted.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.InvitationNotValid, accepted.OperationResult.ErrorKey);
        }

        [Fact]
        public void InviteFriendToRoom_WithUnknownSession_RejectsWithoutNotifying()
        {
            ResultWithNotification<OperationResult> actual = _service.InviteFriendToRoom("unknown", InviteeUserId);
            FriendsScenario.Deliver(actual.Notifications);

            Assert.False(actual.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, actual.OperationResult.ErrorKey);
            Assert.Empty(_inviteeCallback.ReceivedInvitations);
        }

        [Fact]
        public void InviteFriendToRoom_WithAPlayerWhoIsNotAFriend_RejectsWithoutNotifying()
        {
            ResultWithNotification<OperationResult> actual =
                _service.InviteFriendToRoom(_inviterToken, NotAFriendUserId);
            FriendsScenario.Deliver(actual.Notifications);

            Assert.False(actual.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Friends.CannotInvite, actual.OperationResult.ErrorKey);
            Assert.Empty(_inviteeCallback.ReceivedInvitations);
        }

        private ResultWithNotification<OperationResult> Invite()
        {
            ResultWithNotification<OperationResult> result = _service.InviteFriendToRoom(_inviterToken, InviteeUserId);
            FriendsScenario.Deliver(result.Notifications);

            return result;
        }

        private string StartSession(int userId, string nickname, FriendsCallbackStub callback)
        {
            Assert.True(_registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, nickname),
                out string token, out SessionEnd replacedSession));
            _registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, "friends" + userId),
                callback, Array.Empty<int>());

            return token;
        }

        private sealed class BlockedInviterRepository : NoBlocksRepository
        {
            public override BlockListLookup FindBlocksInvolvingUser(int userId)
            {
                BlockRelationship block = new BlockRelationship
                {
                    BlockerUserId = InviteeUserId,
                    BlockedUserId = InviterUserId
                };
                return new BlockListLookup { WasLookupSuccessful = true, Relationships = new[] { block } };
            }
        }
    }
}