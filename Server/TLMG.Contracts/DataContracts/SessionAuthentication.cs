using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>
    /// Sign-in status with an error key on failure. On success, the result includes the player's identity for display.
    /// The server derives identity from the session token.
    /// </summary>
    [DataContract]
    public class SessionAuthentication : OperationResult
    {
        /// <summary>Player session token, or null when sign-in fails.</summary>
        [DataMember]
        public string SessionToken { get; set; }

        /// <summary>
        /// Player account identifier for display, or zero on failure. Server operations authenticate the session
        /// independently of this value.
        /// </summary>
        [DataMember]
        public int UserId { get; set; }

        /// <summary>Player nickname, or null when sign-in fails.</summary>
        [DataMember]
        public string Nickname { get; set; }

        /// <summary>
        /// Indicates whether the session is a guest session, so the client can warn that nothing is saved.
        /// </summary>
        [DataMember]
        public bool IsGuest { get; set; }
    }
}