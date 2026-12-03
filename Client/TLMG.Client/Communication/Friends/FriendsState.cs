using System;
using System.Collections.Generic;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsState
    {
        private List<FriendRequest> _pendingRequests;

        internal IReadOnlyList<Friend> Friends { get; private set; }

        internal IReadOnlyList<FriendRequest> PendingRequests
        {
            get { return _pendingRequests; }
        }

        internal void Load(Friend[] friends, FriendRequest[] pendingRequests)
        {
            Friends = friends ?? Array.Empty<Friend>();
            _pendingRequests = new List<FriendRequest>(pendingRequests ?? Array.Empty<FriendRequest>());
        }

        internal void Reset()
        {
            ClearFriends();
            _pendingRequests = null;
        }

        internal void ClearFriends()
        {
            Friends = null;
        }

        internal void AddPendingRequest(FriendRequest friendRequest)
        {
            bool MatchesRequest(FriendRequest listedRequest)
            {
                bool isSameRequest = listedRequest.FriendRequestId == friendRequest.FriendRequestId;

                return isSameRequest;
            }

            if (_pendingRequests != null && !_pendingRequests.Exists(MatchesRequest))
            {
                _pendingRequests.Add(friendRequest);
            }
        }

        internal void RemovePendingRequest(int friendRequestId)
        {
            bool MatchesRequest(FriendRequest listedRequest)
            {
                bool isSameRequest = listedRequest.FriendRequestId == friendRequestId;

                return isSameRequest;
            }

            if (_pendingRequests != null)
            {
                _pendingRequests.RemoveAll(MatchesRequest);
            }
        }

        internal void AddFriend(Friend newFriend)
        {
            if (Friends != null)
            {
                bool isAlreadyListed = false;

                foreach (Friend listedFriend in Friends)
                {
                    isAlreadyListed = isAlreadyListed || listedFriend.UserId == newFriend.UserId;
                }

                if (!isAlreadyListed)
                {
                    List<Friend> updatedFriends = new List<Friend>(Friends);
                    updatedFriends.Add(newFriend);
                    Friends = updatedFriends;
                }
            }

            RemoveRequestsForUser(newFriend.UserId);
        }

        internal void UpdatePresence(Friend friend)
        {
            if (Friends != null && friend != null)
            {
                foreach (Friend listedFriend in Friends)
                {
                    if (listedFriend.UserId == friend.UserId)
                    {
                        listedFriend.IsOnline = friend.IsOnline;
                        listedFriend.AvatarKey = friend.AvatarKey;
                    }
                }
            }
        }

        internal void RemoveGuest(int guestUserId)
        {
            if (Friends != null)
            {
                List<Friend> remainingFriends = new List<Friend>();

                foreach (Friend listedFriend in Friends)
                {
                    if (listedFriend.UserId != guestUserId)
                    {
                        remainingFriends.Add(listedFriend);
                    }
                }

                Friends = remainingFriends;
            }

            RemoveRequestsForUser(guestUserId);
        }

        private void RemoveRequestsForUser(int userId)
        {
            bool MatchesUser(FriendRequest listedRequest)
            {
                bool isSameUser = listedRequest.UserId == userId;

                return isSameUser;
            }

            if (_pendingRequests != null)
            {
                _pendingRequests.RemoveAll(MatchesUser);
            }
        }
    }
}