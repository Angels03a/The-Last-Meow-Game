using System;
using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>An accepted chat message. The echo to the sender confirms acceptance.</summary>
    [DataContract]
    public class ChatMessage
    {
        /// <summary>Destination room.</summary>
        [DataMember]
        public int RoomId { get; set; }

        /// <summary>Identifier supplied by the sender.</summary>
        [DataMember]
        public Guid ClientMessageId { get; set; }

        /// <summary>Sender's account identifier from the active session.</summary>
        [DataMember]
        public int SenderUserId { get; set; }

        /// <summary>Sender's nickname from the active session.</summary>
        [DataMember]
        public string SenderNickname { get; set; }

        /// <summary>Validated and normalized text.</summary>
        [DataMember]
        public string Text { get; set; }

        /// <summary>UTC timestamp assigned when the server accepts the message.</summary>
        [DataMember]
        public DateTime SentAtUtc { get; set; }
    }
}
