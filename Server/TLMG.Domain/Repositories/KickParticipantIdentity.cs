using System;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Repositories
{
    public sealed class KickParticipantIdentity
    {
        public KickParticipantIdentity(int? userId, Guid? guestSessionId)
        {
            UserId = userId;
            GuestSessionId = guestSessionId;
        }

        public int? UserId { get; }

        public Guid? GuestSessionId { get; }

        public bool IsValid
        {
            get
            {
                bool hasRegisteredId = UserId.HasValue && UserId.Value > ValidationRules.NoUserId;
                bool hasGuestId = GuestSessionId.HasValue && GuestSessionId.Value != Guid.Empty;
                bool isRegistered = hasRegisteredId && !GuestSessionId.HasValue;
                bool isGuest = hasGuestId && !UserId.HasValue;
                bool isValid = isRegistered || isGuest;

                return isValid;
            }
        }
    }
}