using System.ServiceModel;

using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>Delivers authoritative room operations and membership changes.</summary>
    [ServiceContract]
    public interface ILobbyManagerCallback
    {
        /// <summary>Reports whether room creation was accepted.</summary>
        /// <param name="operationCreateRoomResult">Created room, or the error key of the rejection.</param>
        [OperationContract(IsOneWay = true)]
        void CreateRoomResult(LobbyRoomTransition operationCreateRoomResult);

        /// <summary>Reports whether entry was authorized.</summary>
        /// <param name="operationEnterLobbyResult">Authorized room, or the error key of the rejection.</param>
        [OperationContract(IsOneWay = true)]
        void EnterLobbyResult(LobbyRoomTransition operationEnterLobbyResult);

        /// <summary>Reports whether the requested departure was accepted.</summary>
        /// <param name="operationLeaveLobbyResult">Acceptance or error key of the departure.</param>
        [OperationContract(IsOneWay = true)]
        void LeaveLobbyResult(OperationResult operationLeaveLobbyResult);

        /// <summary>Delivers the authoritative room state.</summary>
        /// <param name="lobbyRoom">Authoritative state of the room.</param>
        [OperationContract(IsOneWay = true)]
        void OnLobbyRoomChanged(LobbyRoom lobbyRoom);

        /// <summary>Reports whether the readiness change was accepted.</summary>
        /// <param name="playerReadinessChangeResult">Updated room, or the error key of the rejection.</param>
        [OperationContract(IsOneWay = true)]
        void ChangePlayerReadinessResult(LobbyRoomTransition playerReadinessChangeResult);

        /// <summary>Reports whether the card count change was accepted.</summary>
        /// <param name="cardsPerPlayerChangeResult">Updated room, or the error key of the rejection.</param>
        [OperationContract(IsOneWay = true)]
        void ChangeCardsPerPlayerResult(LobbyRoomTransition cardsPerPlayerChangeResult);

        /// <summary>Reports authorization or the reason the match cannot start.</summary>
        /// <param name="matchStartAuthorization">Authorization of the start, or the reason it was rejected.</param>
        [OperationContract(IsOneWay = true)]
        void RequestMatchStartResult(MatchStartAuthorization matchStartAuthorization);

        /// <summary>Acknowledges a pulse or reports an invalid session using an explicit result.</summary>
        /// <param name="sequence">Sequence of the pulse being acknowledged.</param>
        /// <param name="heartbeatResult">Explicit acceptance or failure of the pulse.</param>
        [OperationContract(IsOneWay = true)]
        void LobbyHeartbeatEcho(int sequence, OperationResult heartbeatResult);

        /// <summary>Notifies the affected player of confirmed removal from the identified room.</summary>
        /// <param name="roomId">Identifier of the room the player was removed from.</param>
        [OperationContract(IsOneWay = true)]
        void OnPlayerExpelled(int roomId);
    }
}