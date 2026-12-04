using System.Collections.Generic;

namespace TLMG.Domain.Repositories
{
    public class PendingFriendRequestsLookup
    {
        public bool WasLookupSuccessful { get; set; }

        public List<PendingFriendRequest> Requests { get; set; } = new List<PendingFriendRequest>();
    }
}
