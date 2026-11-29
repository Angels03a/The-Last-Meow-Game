using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class FriendsCallback : FriendshipCallback, IFriendsManagerCallback
    {
        internal FriendsCallback(ServerConnectionManager connection) : base(connection)
        {
        }

        public void FriendsHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                Connection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            Connection.RunOnInterface(DeliverNotification);
        }

        public void InviteFriendToRoomResult(OperationResult operationInviteFriendToRoomResult)
        {
            void DeliverNotification()
            {
                Connection.FriendsNotifications.NotifyInviteFriendResultReceived(operationInviteFriendToRoomResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void AcceptRoomInvitationResult(OperationAcceptRoomInvitationResult operationAcceptRoomInvitationResult)
        {
            void DeliverNotification()
            {
                Connection.NotifyAcceptInvitationResultReceived(operationAcceptRoomInvitationResult);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnRoomInvitationReceived(RoomInvitation roomInvitation)
        {
            void DeliverNotification()
            {
                Connection.NotifyRoomInvitationReceived(roomInvitation);
            }

            Connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}