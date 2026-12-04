using System.Collections.Generic;

namespace TLMG.Domain.Repositories
{
    public class FriendListLookup
    {
        public bool WasFriendListLookupSuccessful { get; set; }

        public List<AcceptedFriend> Friends { get; set; } = new List<AcceptedFriend>();
    }
}