using System;

namespace TLMG.Services.Sessions
{
    internal sealed class RoomInvitationRecord
    {
        public RoomInvitationRecord(
            int invitationId,
            int inviterUserId,
            int inviteeUserId,
            int roomId,
            DateTime createdUtc)
        {
            InvitationId = invitationId;
            InviterUserId = inviterUserId;
            InviteeUserId = inviteeUserId;
            RoomId = roomId;
            LastNotifiedUtc = createdUtc;
        }

        public int InvitationId { get; }

        public int InviterUserId { get; }

        public int InviteeUserId { get; }

        public int RoomId { get; }

        public DateTime LastNotifiedUtc { get; set; }
    }
}