using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    public sealed class RoomInvitationCreation
    {
        public const int NoInvitationId = 0;

        private RoomInvitationCreation(
            FriendsChangeStatus status,
            int invitationId,
            string inviterNickname,
            bool isInviteeNotificationRequired,
            IFriendsManagerCallback inviteeCallback)
        {
            Status = status;
            InvitationId = invitationId;
            InviterNickname = inviterNickname;
            HasInviteeNotificationRequired = isInviteeNotificationRequired;
            InviteeCallback = inviteeCallback;
        }

        public FriendsChangeStatus Status { get; }

        public int InvitationId { get; }

        public string InviterNickname { get; }

        public bool HasInviteeNotificationRequired { get; }

        public IFriendsManagerCallback InviteeCallback { get; }

        public static RoomInvitationCreation CreateRejected(FriendsChangeStatus status)
        {
            RoomInvitationCreation roomInvitationCreation =
                new RoomInvitationCreation(status, NoInvitationId, null, false, null);

            return roomInvitationCreation;
        }

        public static RoomInvitationCreation CreateNotified(
            int invitationId,
            string inviterNickname,
            IFriendsManagerCallback inviteeCallback)
        {
            RoomInvitationCreation roomInvitationCreation = new RoomInvitationCreation(
                FriendsChangeStatus.Applied,
                invitationId,
                inviterNickname,
                true,
                inviteeCallback);

            return roomInvitationCreation;
        }

        public static RoomInvitationCreation CreateWithoutNotification(
            int invitationId,
            string inviterNickname,
            IFriendsManagerCallback inviteeCallback)
        {
            RoomInvitationCreation roomInvitationCreation = new RoomInvitationCreation(
                FriendsChangeStatus.Applied,
                invitationId,
                inviterNickname,
                false,
                inviteeCallback);

            return roomInvitationCreation;
        }
    }
}