using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class FriendsServiceAvatarTests
    {
        private const string CustomAvatarKey = "AVATAR_TIGER";
        private const string UpdatedAvatarKey = "AVATAR_ROCKET";
        private const string GuestChannelId = "guest-friends-avatars";
        private const string RegisteredChannelId = "registered-friends-avatars";

        [Fact]
        public void SendFriendRequest_ToGuest_ProjectsSenderAndReceiverAvatars()
        {
            FriendsScenario scenario = new FriendsScenario();
            GuestSessionStart guest = scenario.Registry.StartGuestSession();
            FriendsCallbackStub guestCallback = new FriendsCallbackStub();
            scenario.Registry.TryUpdateProfile(scenario.AlphaToken, FriendsScenario.AlphaNickname, CustomAvatarKey);
            scenario.Service.SubscribeToFriends(guest.SessionToken, GuestChannelId, guestCallback);

            ResultWithNotification<FriendRequestConfirmation> requestDelivery =
                scenario.Service.SendFriendRequest(scenario.AlphaToken, guest.Nickname);
            FriendsScenario.Deliver(requestDelivery.Notifications);
            FriendRequest receivedRequest = Assert.Single(guestCallback.ReceivedRequests);

            Assert.True(requestDelivery.OperationResult.IsSuccess);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, requestDelivery.OperationResult.SentFriendRequest.AvatarKey);
            Assert.Equal(CustomAvatarKey, receivedRequest.AvatarKey);
            Assert.Equal(FriendsScenario.AlphaUserId, receivedRequest.UserId);
        }

        [Fact]
        public void SubscribeToFriends_WithPendingGuestFriendship_ProjectsUpdatedAvatar()
        {
            FriendsScenario scenario = new FriendsScenario();
            GuestSessionStart guest = scenario.Registry.StartGuestSession();
            scenario.Registry.TryUpdateProfile(scenario.AlphaToken, FriendsScenario.AlphaNickname, CustomAvatarKey);
            FriendRequestConfirmation confirmation =
                scenario.Service.SendFriendRequest(scenario.AlphaToken, guest.Nickname).OperationResult;
            scenario.Registry.TryUpdateProfile(scenario.AlphaToken, FriendsScenario.AlphaNickname, UpdatedAvatarKey);

            FriendsSubscriptionSnapshot subscription = scenario.Service.SubscribeToFriends(
                guest.SessionToken, GuestChannelId, new FriendsCallbackStub()).OperationResult;
            FriendRequest pendingRequest = Assert.Single(subscription.PendingFriendRequests);

            Assert.True(confirmation.IsSuccess);
            Assert.True(subscription.IsSuccess);
            Assert.True(pendingRequest.IsIncoming);
            Assert.Equal(UpdatedAvatarKey, pendingRequest.AvatarKey);
        }

        [Fact]
        public void AcceptFriendRequest_WithGuestFriendship_ProjectsUpdatedAvatars()
        {
            FriendsScenario scenario = new FriendsScenario();
            GuestSessionStart guest = scenario.Registry.StartGuestSession();
            FriendsCallbackStub guestCallback = new FriendsCallbackStub();
            scenario.Service.SubscribeToFriends(guest.SessionToken, GuestChannelId, guestCallback);
            FriendRequestConfirmation confirmation =
                scenario.Service.SendFriendRequest(scenario.AlphaToken, guest.Nickname).OperationResult;
            scenario.Registry.TryUpdateProfile(scenario.AlphaToken, FriendsScenario.AlphaNickname, UpdatedAvatarKey);

            ResultWithNotification<FriendshipAcceptance> acceptanceDelivery = scenario.Service.AcceptFriendRequest(
                guest.SessionToken, confirmation.SentFriendRequest.FriendRequestId);
            FriendsScenario.Deliver(acceptanceDelivery.Notifications);

            Assert.True(acceptanceDelivery.OperationResult.IsSuccess);
            Assert.Equal(UpdatedAvatarKey, acceptanceDelivery.OperationResult.NewFriend.AvatarKey);
            Assert.Equal(UpdatedAvatarKey, Assert.Single(guestCallback.AddedFriends).AvatarKey);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, Assert.Single(scenario.AlphaCallback.AddedFriends).AvatarKey);
        }

        [Fact]
        public void SubscribeToFriends_WithMissingStoredAvatar_UsesDefaultAndNotifiesCurrentAvatar()
        {
            FriendsScenario scenario = new FriendsScenario(false);
            scenario.Repository.Seed(
                FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId, FriendshipState.Accepted);
            scenario.Registry.TryUpdateProfile(scenario.BravoToken, FriendsScenario.BravoNickname, CustomAvatarKey);

            ResultWithNotification<FriendsSubscriptionSnapshot> subscriptionDelivery =
                scenario.Service.SubscribeToFriends(
                    scenario.BravoToken, RegisteredChannelId, new FriendsCallbackStub());
            FriendsScenario.Deliver(subscriptionDelivery.Notifications);

            Assert.True(subscriptionDelivery.OperationResult.IsSuccess);
            Friend acceptedFriend = Assert.Single(subscriptionDelivery.OperationResult.Friends);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, acceptedFriend.AvatarKey);
            Assert.Equal(CustomAvatarKey, Assert.Single(scenario.AlphaCallback.PresenceChanges).AvatarKey);
        }

        [Fact]
        public void SubscribeFriendsChannel_WhenProfileChanges_KeepsCapturedIdentity()
        {
            FriendsScenario scenario = new FriendsScenario(false);
            scenario.Registry.TryUpdateProfile(scenario.BravoToken, FriendsScenario.BravoNickname, CustomAvatarKey);
            SessionChannelCaller caller = new SessionChannelCaller(scenario.BravoToken, RegisteredChannelId);

            FriendsSubscription subscription = scenario.Registry.SubscribeFriendsChannel(
                caller, new FriendsCallbackStub(), new[] { FriendsScenario.AlphaUserId });
            scenario.Registry.TryUpdateProfile(scenario.BravoToken, FriendsScenario.BravoNickname, UpdatedAvatarKey);

            Assert.Equal(FriendsChangeStatus.Applied, subscription.Status);
            Assert.Equal(CustomAvatarKey, subscription.AvatarKey);
        }

        [Fact]
        public void EndSessionByFriendsChannel_WithUpdatedProfile_NotifiesCurrentAvatar()
        {
            FriendsScenario scenario = new FriendsScenario(false);
            scenario.Repository.Seed(
                FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId, FriendshipState.Accepted);
            scenario.Service.SubscribeToFriends(scenario.BravoToken, RegisteredChannelId, new FriendsCallbackStub());
            scenario.Registry.TryUpdateProfile(scenario.BravoToken, FriendsScenario.BravoNickname, UpdatedAvatarKey);

            FriendsScenario.Deliver(scenario.Service.EndSessionByFriendsChannel(RegisteredChannelId));

            Friend offlineFriend = Assert.Single(scenario.AlphaCallback.PresenceChanges);
            Assert.False(offlineFriend.IsOnline);
            Assert.Equal(FriendsScenario.BravoUserId, offlineFriend.UserId);
            Assert.Equal(UpdatedAvatarKey, offlineFriend.AvatarKey);
        }

        [Fact]
        public void EndSession_WithUpdatedProfile_PreservesAvatarInDeparture()
        {
            FriendsScenario scenario = new FriendsScenario(false);
            scenario.Repository.Seed(
                FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId, FriendshipState.Accepted);
            scenario.Service.SubscribeToFriends(scenario.BravoToken, RegisteredChannelId, new FriendsCallbackStub());
            scenario.Registry.TryUpdateProfile(scenario.BravoToken, FriendsScenario.BravoNickname, CustomAvatarKey);

            bool wasEnded = scenario.Registry.EndSession(scenario.BravoToken, out SessionEnd sessionEnd);
            Assert.True(wasEnded);
            FriendsScenario.Deliver(SessionNotificationHelper.CreateSessionEndNotifications(sessionEnd));

            Assert.Equal(CustomAvatarKey, sessionEnd.AvatarKey);
            Friend offlineFriend = Assert.Single(scenario.AlphaCallback.PresenceChanges);
            Assert.False(offlineFriend.IsOnline);
            Assert.Equal(CustomAvatarKey, offlineFriend.AvatarKey);
        }
    }
}