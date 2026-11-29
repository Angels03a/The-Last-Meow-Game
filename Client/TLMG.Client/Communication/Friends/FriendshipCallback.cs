using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    public abstract class FriendshipCallback : IHeartbeatCallback
    {
        internal FriendshipCallback(ServerConnectionManager connection)
        {
            Connection = connection;
        }

        internal ServerConnectionManager Connection { get; }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void SubscribeToFriendsResult(OperationSubscribeToFriendsResult operationSubscribeToFriendsResult)
        {
            void DeliverNotification()
            {
                Connection.NotifyFriendListReceived(operationSubscribeToFriendsResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendPresenceChanged(Friend friend)
        {
            void DeliverNotification()
            {
                Connection.NotifyFriendPresenceChanged(friend);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendRequestReceived(FriendRequest friendRequest)
        {
            void DeliverNotification()
            {
                Connection.NotifyFriendRequestReceived(friendRequest);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnFriendAdded(Friend friend)
        {
            void DeliverNotification()
            {
                Connection.NotifyFriendAdded(friend);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void SendFriendRequestResult(
            OperationSendFriendRequestResult operationSendFriendRequestResult)
        {
            void DeliverNotification()
            {
                Connection.NotifySendFriendRequestResultReceived(operationSendFriendRequestResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void AcceptFriendRequestResult(
            OperationAcceptFriendRequestResult operationAcceptFriendRequestResult)
        {
            void DeliverNotification()
            {
                Connection.NotifyAcceptFriendRequestResultReceived(operationAcceptFriendRequestResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void DeclineFriendRequestResult(
            OperationDeclineFriendRequestResult operationDeclineFriendRequestResult)
        {
            void DeliverNotification()
            {
                Connection.NotifyDeclineFriendRequestResultReceived(operationDeclineFriendRequestResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}