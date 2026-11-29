using System;
using System.Collections.Generic;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsNotifications
    {
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private readonly ServerConnectionManager _connection;
        private readonly FriendsState _state;

        internal FriendsNotifications(ServerConnectionManager connection, FriendsState state)
        {
            _connection = connection;
            _state = state;
        }

        internal event EventHandler<ServerEventArgs<OperationSubscribeToFriendsResult>> FriendListReceived;

        internal event EventHandler<ServerEventArgs<Friend>> FriendPresenceChanged;

        internal event EventHandler<ServerEventArgs<FriendRequest>> FriendRequestReceived;

        internal event EventHandler<ServerEventArgs<Friend>> FriendAdded;

        internal event EventHandler<ServerEventArgs<OperationSendFriendRequestResult>> SendFriendRequestResultReceived;

        internal event EventHandler<ServerEventArgs<OperationAcceptFriendRequestResult>>
            AcceptFriendRequestResultReceived;

        internal event EventHandler<ServerEventArgs<OperationDeclineFriendRequestResult>>
            DeclineFriendRequestResultReceived;

        internal event EventHandler<ServerEventArgs<OperationResult>> InviteFriendResultReceived;

        internal IReadOnlyList<Friend> Friends { get { return _state.Friends; } }

        internal IReadOnlyList<FriendRequest> PendingRequests { get { return _state.PendingRequests; } }

        internal void NotifyFriendListReceived(
            OperationSubscribeToFriendsResult operationSubscribeToFriendsResult)
        {
            operationSubscribeToFriendsResult = OperationResultNormalizer.Normalize(operationSubscribeToFriendsResult,
                UnexpectedErrorKey);
            if (operationSubscribeToFriendsResult.IsSuccess)
            {
                _connection.ConfirmFriendsSubscription();
                _state.Load(operationSubscribeToFriendsResult.Friends,
                    operationSubscribeToFriendsResult.PendingFriendRequests);
            }

            FriendListReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationSubscribeToFriendsResult>(operationSubscribeToFriendsResult));
        }

        internal void NotifyFriendPresenceChanged(Friend friend)
        {
            bool isGuestGoneOffline = friend != null && friend.UserId < ServerConnectionManager.NoUserId
                && !friend.IsOnline;

            if (isGuestGoneOffline)
            {
                _state.RemoveGuest(friend.UserId);
            }
            else
            {
                _state.UpdatePresence(friend);
            }

            FriendPresenceChanged?.Invoke(_connection, new ServerEventArgs<Friend>(friend));
        }

        internal void NotifyFriendRequestReceived(FriendRequest friendRequest)
        {
            if (friendRequest != null)
            {
                _state.AddPendingRequest(friendRequest);
                FriendRequestReceived?.Invoke(_connection, new ServerEventArgs<FriendRequest>(friendRequest));
            }
        }

        internal void NotifyFriendAdded(Friend friend)
        {
            if (friend != null)
            {
                _state.AddFriend(friend);
                FriendAdded?.Invoke(_connection, new ServerEventArgs<Friend>(friend));
            }
        }

        internal void NotifySendFriendRequestResultReceived(OperationSendFriendRequestResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            if (result.IsSuccess && result.SentFriendRequest != null)
            {
                _state.AddPendingRequest(result.SentFriendRequest);
            }

            if (result.IsSuccess && result.NewFriend != null)
            {
                _state.AddFriend(result.NewFriend);
            }

            SendFriendRequestResultReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationSendFriendRequestResult>(result));
        }

        internal void NotifyAcceptFriendRequestResultReceived(OperationAcceptFriendRequestResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            if (result.IsSuccess)
            {
                _state.RemovePendingRequest(result.FriendRequestId);
            }

            if (result.IsSuccess && result.NewFriend != null)
            {
                _state.AddFriend(result.NewFriend);
            }

            AcceptFriendRequestResultReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationAcceptFriendRequestResult>(result));
        }

        internal void NotifyDeclineFriendRequestResultReceived(OperationDeclineFriendRequestResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            if (result.IsSuccess)
            {
                _state.RemovePendingRequest(result.FriendRequestId);
            }

            DeclineFriendRequestResultReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationDeclineFriendRequestResult>(result));
        }

        internal void NotifyInviteFriendResultReceived(
            OperationResult operationInviteFriendToRoomResult)
        {
            operationInviteFriendToRoomResult = OperationResultNormalizer.Normalize(operationInviteFriendToRoomResult,
                UnexpectedErrorKey);
            InviteFriendResultReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationResult>(operationInviteFriendToRoomResult));
        }
    }
}