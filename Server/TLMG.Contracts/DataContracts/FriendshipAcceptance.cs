using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Result of accepting an incoming friend request.</summary>
    [DataContract]
    public class FriendshipAcceptance : OperationResult
    {
        /// <summary>Identifier to remove from the pending requests, or zero on failure.</summary>
        [DataMember]
        public int FriendRequestId { get; set; }

        /// <summary>New friend with current presence, or null on failure.</summary>
        [DataMember]
        public Friend NewFriend { get; set; }
    }
}
