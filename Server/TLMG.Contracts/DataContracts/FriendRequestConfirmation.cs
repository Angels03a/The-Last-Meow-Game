using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>
    /// Result of requesting friendship by nickname. On success, exactly one of SentFriendRequest and NewFriend is
    /// populated.
    /// </summary>
    [DataContract]
    public class FriendRequestConfirmation : OperationResult
    {
        /// <summary>New or reactivated pending request, or null on automatic acceptance or failure.</summary>
        [DataMember]
        public FriendRequest SentFriendRequest { get; set; }

        /// <summary>New friend when the other player already had a pending request, otherwise null.</summary>
        [DataMember]
        public Friend NewFriend { get; set; }
    }
}
