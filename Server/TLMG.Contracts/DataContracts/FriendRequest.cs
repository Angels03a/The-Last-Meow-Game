using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Pending friendship from the perspective of the player viewing it.</summary>
    [DataContract]
    public class FriendRequest
    {
        /// <summary>Identifier used to accept or decline the pending friendship.</summary>
        [DataMember]
        public int FriendRequestId { get; set; }

        /// <summary>Identifier of the other participant, regardless of who sent the request.</summary>
        [DataMember]
        public int UserId { get; set; }

        /// <summary>Display name of the other participant in the pending request.</summary>
        [DataMember]
        public string Nickname { get; set; }

        /// <summary>Public avatar key of the other participant, normalized by the server.</summary>
        [DataMember]
        public string AvatarKey { get; set; }

        /// <summary>True when the viewing player received the request.</summary>
        [DataMember]
        public bool IsIncoming { get; set; }
    }
}