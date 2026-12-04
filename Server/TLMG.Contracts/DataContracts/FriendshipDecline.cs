using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Result of declining an incoming friend request.</summary>
    [DataContract]
    public class FriendshipDecline : OperationResult
    {
        /// <summary>Identifier of the declined request to remove from pending requests, or zero on failure.</summary>
        [DataMember]
        public int FriendRequestId { get; set; }
    }
}
