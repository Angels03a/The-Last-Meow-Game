using System;
using System.ServiceModel;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    public partial class ServiceImplementation : IFriendsManager
    {
        private bool _isFriendsChannelObserved;
        private string _friendsChannelId;

        public void SubscribeToFriends(string sessionToken)
        {
            LogChannelOperation("Friends", "SubscribeToFriends", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();
            ObserveFriendsChannel();

            ResultWithNotification<FriendsSubscriptionSnapshot> friendsSubscriptionDelivery =
                _friendsService.SubscribeToFriends(sessionToken, _friendsChannelId, callback);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(friendsSubscriptionDelivery.Notifications);

            void NotifyCaller()
            {
                callback.SubscribeToFriendsResult(friendsSubscriptionDelivery.OperationResult);
            }
        }

        public void InviteFriendToRoom(string sessionToken, int friendUserId)
        {
            LogChannelOperation("Friends", "InviteFriendToRoom", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();

            ResultWithNotification<OperationResult> roomInvitationDelivery =
                _roomInvitationService.InviteFriendToRoom(sessionToken, friendUserId);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(roomInvitationDelivery.Notifications);

            void NotifyCaller()
            {
                callback.InviteFriendToRoomResult(roomInvitationDelivery.OperationResult);
            }
        }

        public void AcceptRoomInvitation(string sessionToken, int invitationId)
        {
            LogChannelOperation("Friends", "AcceptRoomInvitation", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();

            ResultWithNotification<RoomInvitationAdmission> roomAdmissionDelivery =
                _roomInvitationService.AcceptRoomInvitation(sessionToken, invitationId);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(roomAdmissionDelivery.Notifications);

            void NotifyCaller()
            {
                callback.AcceptRoomInvitationResult(roomAdmissionDelivery.OperationResult);
            }
        }

        public void SendFriendRequest(string sessionToken, string friendNickname)
        {
            LogChannelOperation("Friends", "SendFriendRequest", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();

            ResultWithNotification<FriendRequestConfirmation> friendRequestDelivery =
                _friendsService.SendFriendRequest(sessionToken, friendNickname);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(friendRequestDelivery.Notifications);

            void NotifyCaller()
            {
                callback.SendFriendRequestResult(friendRequestDelivery.OperationResult);
            }
        }

        public void AcceptFriendRequest(string sessionToken, int friendRequestId)
        {
            LogChannelOperation("Friends", "AcceptFriendRequest", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();

            ResultWithNotification<FriendshipAcceptance> friendshipAcceptanceDelivery =
                _friendsService.AcceptFriendRequest(sessionToken, friendRequestId);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(friendshipAcceptanceDelivery.Notifications);

            void NotifyCaller()
            {
                callback.AcceptFriendRequestResult(friendshipAcceptanceDelivery.OperationResult);
            }
        }

        public void DeclineFriendRequest(string sessionToken, int friendRequestId)
        {
            LogChannelOperation("Friends", "DeclineFriendRequest", sessionToken);
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();

            ResultWithNotification<FriendshipDecline> friendshipDeclineDelivery =
                _friendsService.DeclineFriendRequest(sessionToken, friendRequestId);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(friendshipDeclineDelivery.Notifications);

            void NotifyCaller()
            {
                callback.DeclineFriendRequestResult(friendshipDeclineDelivery.OperationResult);
            }
        }

        private void ObserveFriendsChannel()
        {
            if (!_isFriendsChannelObserved)
            {
                IContextChannel friendsChannel = OperationContext.Current.Channel;
                _friendsChannelId = friendsChannel.SessionId;
                friendsChannel.Closed += OnFriendsChannelClosed;
                friendsChannel.Faulted += OnFriendsChannelFaulted;
                _isFriendsChannelObserved = true;
            }
        }

        private void OnFriendsChannelClosed(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Friends", "Closed", sender);
            OnFriendsChannelEnded(sender, eventArguments);
        }

        private void OnFriendsChannelFaulted(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Friends", "Faulted", sender);
            OnFriendsChannelEnded(sender, eventArguments);
        }

        private void OnFriendsChannelEnded(object sender, EventArgs eventArguments)
        {
            EndSessionOfFriendsChannel();
        }

        private void EndSessionOfFriendsChannel()
        {
            SafeNotifyAll(_friendsService.EndSessionByFriendsChannel(_friendsChannelId));
        }

        void IFriendsManager.FriendsHeartbeat(string sessionToken, int sequence, int confirmedSequence)
        {
            IFriendsManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IFriendsManagerCallback>();
            SessionChannelCaller caller = new SessionChannelCaller(sessionToken, _friendsChannelId);
            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Friends, sequence, confirmedSequence);
            SafeNotifyAll(_sessionRegistry.ProcessHeartbeat(caller, pulse, callback.FriendsHeartbeatEcho));
        }
    }
}