using System;
using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Repositories;
using TLMG.Services.Helpers;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    public class FriendsService
    {
        private readonly IFriendsChannelRegistry _sessionRegistry;
        private readonly FriendsSubscriptionService _subscriptionService;
        private readonly FriendRequestService _requestService;
        private readonly FriendRequestAnswerService _answerService;

        public FriendsService(IFriendshipRepository friendshipRepository, IFriendsChannelRegistry sessionRegistry,
            IFriendsSessionAccess sessionAccess, BlockPolicy blockPolicy)
        {
            _sessionRegistry = sessionRegistry;
            FriendshipNotifications friendshipNotifications = new FriendshipNotifications(sessionRegistry);
            RegisteredFriendshipService registeredFriendshipService = new RegisteredFriendshipService(
                friendshipRepository, blockPolicy, friendshipNotifications);
            _subscriptionService = new FriendsSubscriptionService(
                friendshipRepository, sessionRegistry, sessionAccess, blockPolicy);
            _requestService = new FriendRequestService(sessionRegistry, sessionAccess,
                registeredFriendshipService, friendshipNotifications);
            _answerService = new FriendRequestAnswerService(friendshipRepository, sessionRegistry,
                sessionAccess, friendshipNotifications);
        }

        public ResultWithNotification<FriendsSubscriptionSnapshot> SubscribeToFriends(
            string sessionToken, string channelId, IFriendsManagerCallback friendsCallback)
        {
            ResultWithNotification<FriendsSubscriptionSnapshot> subscriptionDelivery =
                _subscriptionService.SubscribeToFriends(sessionToken, channelId, friendsCallback);

            return subscriptionDelivery;
        }

        public ResultWithNotification<FriendRequestConfirmation> SendFriendRequest(
            string sessionToken, string friendNickname)
        {
            ResultWithNotification<FriendRequestConfirmation> friendRequestDelivery =
                _requestService.SendFriendRequest(sessionToken, friendNickname);

            return friendRequestDelivery;
        }

        public ResultWithNotification<FriendshipAcceptance> AcceptFriendRequest(
            string sessionToken, int friendRequestId)
        {
            ResultWithNotification<FriendshipAcceptance> acceptanceDelivery =
                _answerService.AcceptFriendRequest(sessionToken, friendRequestId);

            return acceptanceDelivery;
        }

        public ResultWithNotification<FriendshipDecline> DeclineFriendRequest(string sessionToken, int friendRequestId)
        {
            ResultWithNotification<FriendshipDecline> declineDelivery =
                _answerService.DeclineFriendRequest(sessionToken, friendRequestId);

            return declineDelivery;
        }

        public IReadOnlyList<Action> EndSessionByFriendsChannel(string channelId)
        {
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            if (_sessionRegistry.TryEndSessionByFriendsChannel(channelId, out SessionEnd sessionEnd))
            {
                notifications = SessionNotificationHelper.CreateSessionEndNotifications(sessionEnd);
            }

            return notifications;
        }
    }
}