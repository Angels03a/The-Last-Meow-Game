using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Public identity and online presence of an accepted friend.</summary>
    [DataContract]
    public class Friend
    {
        /// <summary>Identifier used to invite the friend or target friendship operations.</summary>
        [DataMember]
        public int UserId { get; set; }

        /// <summary>Display name visible to the player viewing the friendship.</summary>
        [DataMember]
        public string Nickname { get; set; }

        /// <summary>Public avatar key normalized by the server.</summary>
        [DataMember]
        public string AvatarKey { get; set; }

        /// <summary>Indicates whether the friend has an active friends channel.</summary>
        [DataMember]
        public bool IsOnline { get; set; }
    }
}