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
            bool shouldNotifyInvitee,
            IFriendsManagerCallback inviteeCallback)
        {
            Status = status;
            InvitationId = invitationId;
            InviterNickname = inviterNickname;
            ShouldNotifyInvitee = shouldNotifyInvitee;
            InviteeCallback = inviteeCallback;
        }

        public FriendsChangeStatus Status { get; }

        public int InvitationId { get; }

        public string InviterNickname { get; }

        public bool ShouldNotifyInvitee { get; }

        public IFriendsManagerCallback InviteeCallback { get; }

        public static RoomInvitationCreation CreateRejected(FriendsChangeStatus status)
        {
            RoomInvitationCreation roomInvitationCreation =
                new RoomInvitationCreation(status, NoInvitationId, null, false, null);

            return roomInvitationCreation;
        }

        public static RoomInvitationCreation CreateApplied(
            int invitationId,
            string inviterNickname,
            bool shouldNotifyInvitee,
            IFriendsManagerCallback inviteeCallback)
        {
            RoomInvitationCreation roomInvitationCreation = new RoomInvitationCreation(
                FriendsChangeStatus.Applied,
                invitationId,
                inviterNickname,
                shouldNotifyInvitee,
                inviteeCallback);

            return roomInvitationCreation;
        }
    }
}