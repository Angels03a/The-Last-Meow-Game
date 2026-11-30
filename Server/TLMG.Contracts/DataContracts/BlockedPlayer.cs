using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>
    /// Represents a player blocked by the requesting account,
    /// without exposing incoming blocks.
    /// </summary>
    [DataContract]
    public sealed class BlockedPlayer
    {
        /// <summary>Account identifier used to unblock the player.</summary>
        [DataMember]
        public int UserId { get; set; }

        /// <summary>Public display name of the blocked player.</summary>
        [DataMember]
        public string Nickname { get; set; }

        /// <summary>Public avatar key normalized against the avatar catalog.</summary>
        [DataMember]
        public string AvatarKey { get; set; }
    }
}