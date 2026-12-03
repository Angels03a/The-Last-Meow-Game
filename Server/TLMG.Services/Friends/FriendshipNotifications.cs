using System;
using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal sealed class FriendshipNotifications
    {
        private readonly IFriendsChannelRegistry _sessionRegistry;

        internal FriendshipNotifications(IFriendsChannelRegistry sessionRegistry)
        {
            _sessionRegistry = sessionRegistry;
        }

        internal IReadOnlyList<Action> CreateRequestReceivedNotifications(PlayerSession senderSession,
            int receiverUserId, int friendshipId)
        {
            List<Action> notifications = new List<Action>();
            IFriendsManagerCallback receiverCallback = _sessionRegistry.FindFriendsCallbackOfUser(receiverUserId);

            if (receiverCallback != null)
            {
                FriendRequest receivedRequest = new FriendRequest
                {
                    FriendRequestId = friendshipId,
                    UserId = senderSession.UserId,
                    Nickname = senderSession.Nickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(senderSession.AvatarKey),
                    IsIncoming = true
                };
                FriendRequestNotification notification =
                    new FriendRequestNotification(receiverCallback, receivedRequest);
                notifications.Add(notification.Send);
            }

            IReadOnlyList<Action> readOnlyNotifications = notifications.AsReadOnly();

            return readOnlyNotifications;
        }

        internal IReadOnlyList<Action> CompleteFriendship(PlayerSession playerSession, Friend newFriend)
        {
            FriendsAddition friendsAddition = _sessionRegistry.AddFriendshipToOnlineChannels(
                playerSession.UserId, newFriend.UserId);
            List<Action> notifications = new List<Action>();
            newFriend.AvatarKey = AvatarCatalog.NormalizeKey(newFriend.AvatarKey);
            newFriend.IsOnline = friendsAddition.IsSecondOnline;

            if (friendsAddition.IsFirstOnline)
            {
                FriendAddedNotification firstNotification = new FriendAddedNotification(
                    friendsAddition.FirstCallback, newFriend);
                notifications.Add(firstNotification.Send);
            }

            if (friendsAddition.IsSecondOnline)
            {
                Friend firstAsFriend = new Friend
                {
                    UserId = playerSession.UserId,
                    Nickname = playerSession.Nickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(playerSession.AvatarKey),
                    IsOnline = friendsAddition.IsFirstOnline
                };
                FriendAddedNotification secondNotification = new FriendAddedNotification(
                    friendsAddition.SecondCallback, firstAsFriend);
                notifications.Add(secondNotification.Send);
            }

            IReadOnlyList<Action> readOnlyNotifications = notifications.AsReadOnly();

            return readOnlyNotifications;
        }

        private sealed class FriendRequestNotification
        {
            private readonly IFriendsManagerCallback _callback;
            private readonly FriendRequest _friendRequest;

            internal FriendRequestNotification(IFriendsManagerCallback callback, FriendRequest friendRequest)
            {
                _callback = callback;
                _friendRequest = friendRequest;
            }

            internal void Send()
            {
                _callback.OnFriendRequestReceived(_friendRequest);
            }
        }

        private sealed class FriendAddedNotification
        {
            private readonly IFriendsManagerCallback _callback;
            private readonly Friend _friend;

            internal FriendAddedNotification(IFriendsManagerCallback callback, Friend friend)
            {
                _callback = callback;
                _friend = friend;
            }

            internal void Send()
            {
                _callback.OnFriendAdded(_friend);
            }
        }
    }
}