namespace TLMG.Services.Sessions
{
    public sealed class RoomInvitationAcceptance
    {
        private RoomInvitationAcceptance(FriendsChangeStatus status, int userId, int roomId)
        {
            Status = status;
            UserId = userId;
            RoomId = roomId;
        }

        public FriendsChangeStatus Status { get; }

        public int UserId { get; }

        public int RoomId { get; }

        public static RoomInvitationAcceptance CreateRejected(FriendsChangeStatus status, int userId)
        {
            RoomInvitationAcceptance roomInvitationAcceptance =
                new RoomInvitationAcceptance(status, userId, LobbyMembershipChange.NoRoomId);

            return roomInvitationAcceptance;
        }

        public static RoomInvitationAcceptance CreateApplied(int userId, int roomId)
        {
            RoomInvitationAcceptance roomInvitationAcceptance =
                new RoomInvitationAcceptance(FriendsChangeStatus.Applied, userId, roomId);

            return roomInvitationAcceptance;
        }
    }
}