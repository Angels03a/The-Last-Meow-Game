using System.ServiceModel;

using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>Delivers authoritative room operations and membership changes.</summary>
    [ServiceContract]
    public interface ILobbyManagerCallback
    {
        /// <summary>Reports whether room creation was accepted.</summary>
        [OperationContract(IsOneWay = true)]
        void CreateRoomResult(LobbyRoomTransition operationCreateRoomResult);

        /// <summary>Reports whether entry was authorized.</summary>
        [OperationContract(IsOneWay = true)]
        void EnterLobbyResult(LobbyRoomTransition operationEnterLobbyResult);

        /// <summary>Reports whether the requested departure was accepted.</summary>
        [OperationContract(IsOneWay = true)]
        void LeaveLobbyResult(OperationResult operationLeaveLobbyResult);

        /// <summary>Delivers the authoritative room state.</summary>
        [OperationContract(IsOneWay = true)]
        void OnLobbyRoomChanged(LobbyRoom lobbyRoom);

        /// <summary>Reports whether the readiness change was accepted.</summary>
        [OperationContract(IsOneWay = true)]
        void ChangePlayerReadinessResult(LobbyRoomTransition playerReadinessChangeResult);

        /// <summary>Reports whether the card count change was accepted.</summary>
        [OperationContract(IsOneWay = true)]
        void ChangeCardsPerPlayerResult(LobbyRoomTransition cardsPerPlayerChangeResult);

        /// <summary>Reports authorization or the reason the match cannot start.</summary>
        [OperationContract(IsOneWay = true)]
        void RequestMatchStartResult(MatchStartAuthorization matchStartAuthorization);

        /// <summary>Acknowledges a pulse or reports an invalid session using an explicit result.</summary>
        /// <param name="sequence">Sequence of the pulse being acknowledged.</param>
        /// <param name="heartbeatResult">Explicit acceptance or failure of the pulse.</param>
        [OperationContract(IsOneWay = true)]
        void LobbyHeartbeatEcho(int sequence, OperationResult heartbeatResult);

        /// <summary>Notifies the affected player of confirmed removal from the identified room.</summary>
        [OperationContract(IsOneWay = true)]
        void OnPlayerExpelled(int roomId);
    }
}