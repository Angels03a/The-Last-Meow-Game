using System.ServiceModel;

using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>Delivers chat subscription results, rejections and accepted room messages.</summary>
    [ServiceContract]
    public interface IChatManagerCallback
    {
        /// <summary>Reports whether the chat subscription was accepted.</summary>
        /// <param name="operationSubscribeToChatResult">Acceptance or error key of the subscription.</param>
        [OperationContract(IsOneWay = true)]
        void SubscribeToChatResult(OperationResult operationSubscribeToChatResult);

        /// <summary>Reports only rejected submissions and their correlation identifier.</summary>
        /// <param name="operationSendChatMessageResult">Rejection with its error key and correlation id.</param>
        [OperationContract(IsOneWay = true)]
        void SendChatMessageResult(ChatMessageRejection operationSendChatMessageResult);

        /// <summary>Delivers an accepted room message, including the echo to its sender.</summary>
        /// <param name="chatMessage">Accepted message to show in the room.</param>
        [OperationContract(IsOneWay = true)]
        void OnChatMessageReceived(ChatMessage chatMessage);

        /// <summary>Acknowledges a pulse or reports an invalid session using an explicit result.</summary>
        /// <param name="sequence">Sequence of the pulse being acknowledged.</param>
        /// <param name="heartbeatResult">Explicit acceptance or failure of the pulse.</param>
        [OperationContract(IsOneWay = true)]
        void ChatHeartbeatEcho(int sequence, OperationResult heartbeatResult);
    }
}