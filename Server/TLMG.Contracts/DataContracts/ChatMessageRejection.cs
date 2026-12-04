using System;
using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Rejection of a chat submission. An accepted submission is confirmed by an echo.</summary>
    [DataContract]
    public class ChatMessageRejection : OperationResult
    {
        /// <summary>Submitted identifier, or an empty identifier when the request was missing.</summary>
        [DataMember]
        public Guid ClientMessageId { get; set; }
    }
}
