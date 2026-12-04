using System.Collections.Generic;
using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Friend subscription result with the friends list or an error key for client-side translation.</summary>
    [DataContract]
    public class FriendsSubscriptionSnapshot : OperationResult
    {
        /// <summary>Accepted friends ordered by nickname with their current presence, or null on failure.</summary>
        [DataMember]
        public List<Friend> Friends { get; set; }

        /// <summary>
        /// Incoming and outgoing pending requests, distinguished by FriendRequest.IsIncoming. Empty when none are
        /// pending and null on failure.
        /// </summary>
        [DataMember]
        public List<FriendRequest> PendingFriendRequests { get; set; }
    }
}