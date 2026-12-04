using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Credentials the player enters on the sign-in screen.</summary>
    [DataContract]
    public class LogInCredentials
    {
        /// <summary>Account email address.</summary>
        [DataMember]
        public string Email { get; set; }

        /// <summary>Password entered by the player.</summary>
        [DataMember]
        public string Password { get; set; }
    }
}