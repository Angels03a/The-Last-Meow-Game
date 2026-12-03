using System.ServiceModel;

using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>Combines friendship, invitation and channel health notifications on one connection.</summary>
    [ServiceContract]
    public interface IFriendsManagerCallback : IFriendshipManagerCallback, IRoomInvitationManagerCallback
    {
        /// <summary>Acknowledges a pulse or reports an invalid session using an explicit result.</summary>
        /// <param name="sequence">Sequence of the pulse being acknowledged.</param>
        /// <param name="heartbeatResult">Explicit acceptance or failure of the pulse.</param>
        [OperationContract(IsOneWay = true)]
        void FriendsHeartbeatEcho(int sequence, OperationResult heartbeatResult);
    }
}