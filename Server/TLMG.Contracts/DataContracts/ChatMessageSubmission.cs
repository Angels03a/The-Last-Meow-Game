using System;
using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>A request to send a message to the room chat.</summary>
    [DataContract]
    public class ChatMessageSubmission
    {
        /// <summary>Client identifier for correlating an echo or rejection. It does not prevent duplicates.</summary>
        [DataMember]
        public Guid ClientMessageId { get; set; }

        /// <summary>Room to which the sender must belong.</summary>
        [DataMember]
        public int RoomId { get; set; }

        /// <summary>Text that the server trims and normalizes before validation.</summary>
        [DataMember]
        public string Text { get; set; }
    }
}
