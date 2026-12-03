using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class FriendsCallback : FriendshipCallback, IFriendsManagerCallback
    {
        private readonly HeartbeatConnections _heartbeat;
        private readonly RoomInvitationConnection _invitations;

        internal FriendsCallback(ChannelNotifications dispatch, FriendsNotifications notifications,
            HeartbeatConnections heartbeat, RoomInvitationConnection invitations) : base(dispatch, notifications)
        {
            _heartbeat = heartbeat;
            _invitations = invitations;
        }

        public void FriendsHeartbeatEcho(int sequence, OperationResult heartbeatResult)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, heartbeatResult);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void InviteFriendToRoomResult(OperationResult invitationResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyInviteFriendResultReceived(invitationResult);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void AcceptRoomInvitationResult(RoomInvitationAdmission admission)
        {
            void DeliverNotification()
            {
                _invitations.NotifyAcceptance(admission);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnRoomInvitationReceived(RoomInvitation roomInvitation)
        {
            void DeliverNotification()
            {
                _invitations.NotifyReceived(roomInvitation);
            }

            Dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}