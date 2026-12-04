using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Player input for creating an account.</summary>
    [DataContract]
    public class PlayerAccountRegistration
    {
        /// <summary>Requested nickname.</summary>
        [DataMember]
        public string Nickname { get; set; }

        /// <summary>Account email address.</summary>
        [DataMember]
        public string Email { get; set; }

        /// <summary>
        /// Password entered by the player. The server hashes it and never stores or logs the plaintext.
        /// </summary>
        [DataMember]
        public string Password { get; set; }

        /// <summary>Indicates whether the player accepted the terms and conditions.</summary>
        [DataMember]
        public bool HasAcceptedTerms { get; set; }
    }
}