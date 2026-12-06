using System.ServiceModel;

namespace TLMG.Contracts
{
    /// <summary>
    /// Single friends channel of a session: groups friendship and room invitation operations so the player stays
    /// online through one channel while each part keeps a small interface.
    /// </summary>
    [ServiceContract(CallbackContract = typeof(IFriendsManagerCallback))]
    public interface IFriendsManager : IFriendshipManager, IRoomInvitationManager
    {
        /// <summary>Sends a friends link pulse that the server echoes through the callback.</summary>
        /// <param name="sessionToken">Current token of the session.</param>
        /// <param name="sequence">Sequence number of this pulse.</param>
        /// <param name="confirmedSequence">Latest echo sequence received by the client, or zero when none.</param>
        [OperationContract(IsOneWay = true)]
        void FriendsHeartbeat(string sessionToken, int sequence, int confirmedSequence);
    }
}