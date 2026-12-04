using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Helpers;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal sealed class FriendsSubscriptionService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendsSubscriptionService));

        private readonly IFriendshipRepository _friendshipRepository;
        private readonly IFriendsChannelRegistry _sessionRegistry;
        private readonly IFriendsSessionAccess _sessionAccess;
        private readonly BlockPolicy _blockPolicy;

        internal FriendsSubscriptionService(IFriendshipRepository friendshipRepository,
            IFriendsChannelRegistry sessionRegistry, IFriendsSessionAccess sessionAccess, BlockPolicy blockPolicy)
        {
            _friendshipRepository = friendshipRepository;
            _sessionRegistry = sessionRegistry;
            _sessionAccess = sessionAccess;
            _blockPolicy = blockPolicy;
        }

        internal ResultWithNotification<FriendsSubscriptionSnapshot> SubscribeToFriends(
            string sessionToken, string channelId, IFriendsManagerCallback friendsCallback)
        {
            ResultWithNotification<FriendsSubscriptionSnapshot> subscriptionDelivery;
            PlayerSession playerSession;

            if (_sessionRegistry.TryFindSessionByToken(sessionToken, out playerSession))
            {
                SubscriptionChannel subscriptionChannel = new SubscriptionChannel
                {
                    PlayerSession = playerSession,
                    SessionToken = sessionToken,
                    ChannelId = channelId,
                    FriendsCallback = friendsCallback
                };
                subscriptionDelivery = SubscribeFriendsChannel(subscriptionChannel);
            }
            else
            {
                _log.Warn("Se rechazó la suscripción a los amigos: sesión no válida.");
                FriendsSubscriptionSnapshot rejectedSubscription = new FriendsSubscriptionSnapshot
                {
                    ErrorKey = ErrorKeys.Common.InvalidSession
                };
                subscriptionDelivery = new ResultWithNotification<FriendsSubscriptionSnapshot>(rejectedSubscription);
            }

            return subscriptionDelivery;
        }

        private ResultWithNotification<FriendsSubscriptionSnapshot> SubscribeFriendsChannel(
            SubscriptionChannel subscriptionChannel)
        {
            FriendsSubscriptionSnapshot subscriptionSnapshot = new FriendsSubscriptionSnapshot
            {
                ErrorKey = ErrorKeys.Common.Unexpected
            };
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            FriendsSnapshot friendsSnapshot = LoadFriendsSnapshot(subscriptionChannel.PlayerSession.UserId);

            if (friendsSnapshot.WasSuccessful)
            {
                SessionChannelCaller caller = new SessionChannelCaller(
                    subscriptionChannel.SessionToken, subscriptionChannel.ChannelId);
                FriendsSubscription friendsSubscription = _sessionRegistry.SubscribeFriendsChannel(
                    caller, subscriptionChannel.FriendsCallback, ExtractUserIds(friendsSnapshot.Friends));

                if (friendsSubscription != null && friendsSubscription.Status == FriendsChangeStatus.Applied)
                {
                    subscriptionSnapshot.IsSuccess = true;
                    subscriptionSnapshot.ErrorKey = string.Empty;
                    subscriptionSnapshot.Friends = ConvertToFriends(
                        friendsSnapshot.Friends, friendsSubscription.OnlineFriendUserIds);
                    subscriptionSnapshot.PendingFriendRequests = ConvertToFriendRequests(friendsSnapshot.Requests);
                    Friend onlineFriend = new Friend
                    {
                        UserId = friendsSubscription.UserId,
                        Nickname = friendsSubscription.Nickname,
                        AvatarKey = friendsSubscription.AvatarKey,
                        IsOnline = true
                    };
                    notifications = SessionNotificationHelper.CreatePresenceNotifications(
                        friendsSubscription.PresenceRecipientCallbacks, onlineFriend);
                    _log.InfoFormat("El jugador {0} se suscribió a sus amigos.", friendsSubscription.UserId);
                }
                else if (friendsSubscription != null
                    && friendsSubscription.Status == FriendsChangeStatus.InvalidSession)
                {
                    subscriptionSnapshot.ErrorKey = ErrorKeys.Common.InvalidSession;
                }
            }

            if (!subscriptionSnapshot.IsSuccess)
            {
                _log.WarnFormat("Se rechazó la suscripción a los amigos del jugador {0}: {1}.",
                    subscriptionChannel.PlayerSession.UserId, subscriptionSnapshot.ErrorKey);
            }

            ResultWithNotification<FriendsSubscriptionSnapshot> subscriptionDelivery =
                new ResultWithNotification<FriendsSubscriptionSnapshot>(subscriptionSnapshot, notifications);

            return subscriptionDelivery;
        }

        private FriendsSnapshot LoadFriendsSnapshot(int userId)
        {
            FriendsSnapshot friendsSnapshot = new FriendsSnapshot
            {
                Friends = new List<AcceptedFriend>(),
                Requests = new List<PendingFriendRequest>()
            };
            bool wasLoaded = GuestIdentity.IsGuestUserId(userId) || TryAddAccountFriendships(friendsSnapshot, userId);

            if (wasLoaded)
            {
                AddGuestFriendships(friendsSnapshot, _sessionAccess.FindGuestFriendships(userId), userId);
            }

            friendsSnapshot.WasSuccessful = wasLoaded;

            return friendsSnapshot;
        }

        private bool TryAddAccountFriendships(FriendsSnapshot friendsSnapshot, int userId)
        {
            FriendListLookup friendsLookup = _friendshipRepository.FindAcceptedFriends(userId);
            PendingFriendRequestsLookup pendingLookup = _friendshipRepository.FindPendingFriendRequests(userId);
            bool wasLoaded = false;

            bool hasBothLookups = friendsLookup != null && pendingLookup != null;

            if (hasBothLookups && friendsLookup.WasFriendListLookupSuccessful
                && pendingLookup.WasLookupSuccessful)
            {
                BlockListLookup blocks = _blockPolicy.FindBlocks(userId);

                if (blocks.WasLookupSuccessful)
                {
                    friendsSnapshot.Friends.AddRange(
                        BlockPolicy.FilterVisibleFriends(blocks, userId, friendsLookup.Friends));
                    friendsSnapshot.Requests.AddRange(pendingLookup.Requests);
                    wasLoaded = true;
                }
            }

            return wasLoaded;
        }

        private static void AddGuestFriendships(FriendsSnapshot friendsSnapshot,
            IReadOnlyList<GuestFriendship> friendships, int userId)
        {
            foreach (GuestFriendship friendship in friendships)
            {
                bool isSender = friendship.SenderUserId == userId;
                int otherUserId = friendship.SenderUserId;
                string otherNickname = friendship.SenderNickname;
                string otherAvatarKey = friendship.SenderAvatarKey;

                if (isSender)
                {
                    otherUserId = friendship.ReceiverUserId;
                    otherNickname = friendship.ReceiverNickname;
                    otherAvatarKey = friendship.ReceiverAvatarKey;
                }

                if (friendship.State == GuestFriendshipState.Accepted)
                {
                    friendsSnapshot.Friends.Add(new AcceptedFriend
                    {
                        UserId = otherUserId,
                        Nickname = otherNickname,
                        AvatarKey = otherAvatarKey
                    });
                }
                else
                {
                    friendsSnapshot.Requests.Add(new PendingFriendRequest
                    {
                        FriendshipId = friendship.FriendshipId,
                        OtherUserId = otherUserId,
                        OtherNickname = otherNickname,
                        OtherAvatarKey = otherAvatarKey,
                        IsIncoming = !isSender
                    });
                }
            }
        }

        private static IReadOnlyList<int> ExtractUserIds(List<AcceptedFriend> acceptedFriends)
        {
            List<int> userIds = new List<int>();

            foreach (AcceptedFriend acceptedFriend in acceptedFriends)
            {
                userIds.Add(acceptedFriend.UserId);
            }

            IReadOnlyList<int> readOnlyUserIds = userIds.AsReadOnly();

            return readOnlyUserIds;
        }

        private static List<Friend> ConvertToFriends(List<AcceptedFriend> acceptedFriends,
            IReadOnlyList<int> onlineFriendUserIds)
        {
            HashSet<int> onlineUserIds = new HashSet<int>(onlineFriendUserIds);
            List<Friend> friends = new List<Friend>();

            foreach (AcceptedFriend acceptedFriend in acceptedFriends)
            {
                friends.Add(new Friend
                {
                    UserId = acceptedFriend.UserId,
                    Nickname = acceptedFriend.Nickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(acceptedFriend.AvatarKey),
                    IsOnline = onlineUserIds.Contains(acceptedFriend.UserId)
                });
            }

            return friends;
        }

        private static List<FriendRequest> ConvertToFriendRequests(List<PendingFriendRequest> pendingRequests)
        {
            List<FriendRequest> friendRequests = new List<FriendRequest>();

            foreach (PendingFriendRequest pendingRequest in pendingRequests)
            {
                friendRequests.Add(new FriendRequest
                {
                    FriendRequestId = pendingRequest.FriendshipId,
                    UserId = pendingRequest.OtherUserId,
                    Nickname = pendingRequest.OtherNickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(pendingRequest.OtherAvatarKey),
                    IsIncoming = pendingRequest.IsIncoming
                });
            }

            return friendRequests;
        }

        private sealed class FriendsSnapshot
        {
            internal bool WasSuccessful { get; set; }

            internal List<AcceptedFriend> Friends { get; set; }

            internal List<PendingFriendRequest> Requests { get; set; }
        }

        private sealed class SubscriptionChannel
        {
            internal PlayerSession PlayerSession { get; set; }

            internal string SessionToken { get; set; }

            internal string ChannelId { get; set; }

            internal IFriendsManagerCallback FriendsCallback { get; set; }
        }
    }
}