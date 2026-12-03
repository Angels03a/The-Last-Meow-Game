using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    public abstract class FriendshipCallback : IHeartbeatCallback
    {
        internal FriendshipCallback(ChannelNotifications dispatch, FriendsNotifications notifications)
        {
            Dispatch = dispatch;
            Notifications = notifications;
        }

        internal ChannelNotifications Dispatch { get; }

        internal FriendsNotifications Notifications { get; }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void SubscribeToFriendsResult(FriendsSubscriptionSnapshot operationSubscribeToFriendsResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFriendListReceived(operationSubscribeToFriendsResult);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendPresenceChanged(Friend friend)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFriendPresenceChanged(friend);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendRequestReceived(FriendRequest friendRequest)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFriendRequestReceived(friendRequest);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendAdded(Friend friend)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFriendAdded(friend);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void SendFriendRequestResult(
            FriendRequestConfirmation operationSendFriendRequestResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifySendFriendRequestResultReceived(operationSendFriendRequestResult);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void AcceptFriendRequestResult(
            FriendshipAcceptance operationAcceptFriendRequestResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyAcceptFriendRequestResultReceived(
                    operationAcceptFriendRequestResult);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void DeclineFriendRequestResult(
            FriendshipDecline operationDeclineFriendRequestResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyDeclineFriendRequestResultReceived(
                    operationDeclineFriendRequestResult);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}