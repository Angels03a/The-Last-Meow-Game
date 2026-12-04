using System;
using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;

namespace TLMG.Services.Tests
{
    internal sealed class FriendsCallbackStub : IFriendsManagerCallback
    {
        internal List<FriendRequest> ReceivedRequests { get; } = new List<FriendRequest>();

        internal List<Friend> AddedFriends { get; } = new List<Friend>();

        internal List<Friend> PresenceChanges { get; } = new List<Friend>();

        internal List<RoomInvitation> ReceivedInvitations { get; } = new List<RoomInvitation>();

        internal Exception PresenceFailure { get; set; }

        internal int OtherCallCount { get; private set; }

        public void SubscribeToFriendsResult(FriendsSubscriptionSnapshot operationSubscribeToFriendsResult)
        {
            OtherCallCount++;
        }

        public void InviteFriendToRoomResult(OperationResult operationInviteFriendToRoomResult)
        {
            OtherCallCount++;
        }

        public void AcceptRoomInvitationResult(RoomInvitationAdmission operationAcceptRoomInvitationResult)
        {
            OtherCallCount++;
        }

        public void OnFriendPresenceChanged(Friend friend)
        {
            PresenceChanges.Add(friend);
            OtherCallCount++;
            if (PresenceFailure != null)
            {
                throw PresenceFailure;
            }
        }

        public void OnRoomInvitationReceived(RoomInvitation roomInvitation)
        {
            ReceivedInvitations.Add(roomInvitation);
            OtherCallCount++;
        }

        public void SendFriendRequestResult(FriendRequestConfirmation operationSendFriendRequestResult)
        {
            OtherCallCount++;
        }

        public void AcceptFriendRequestResult(FriendshipAcceptance operationAcceptFriendRequestResult)
        {
            OtherCallCount++;
        }

        public void DeclineFriendRequestResult(FriendshipDecline operationDeclineFriendRequestResult)
        {
            OtherCallCount++;
        }

        public void OnFriendRequestReceived(FriendRequest friendRequest)
        {
            ReceivedRequests.Add(friendRequest);
        }

        public void OnFriendAdded(Friend friend)
        {
            AddedFriends.Add(friend);
        }

        public void FriendsHeartbeatEcho(int sequence, OperationResult heartbeatResult)
        {
        }
    }
}