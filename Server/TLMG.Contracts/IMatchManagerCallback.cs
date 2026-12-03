using System.ServiceModel;

using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>Delivers authoritative match results and private views to the subscribed player.</summary>
    [ServiceContract]
    public interface IMatchManagerCallback
    {
        /// <summary>Reports whether the catch attempt was accepted.</summary>
        /// <param name="kittenCatchAttemptResult">Acceptance or rejection of the catch attempt.</param>
        [OperationContract(IsOneWay = true)]
        void TryCatchFugitiveKittenResult(OperationResult kittenCatchAttemptResult);

        /// <summary>Reports whether the deadline check was accepted.</summary>
        /// <param name="kittenDeadlineCheckResult">Acceptance or rejection of the deadline check.</param>
        [OperationContract(IsOneWay = true)]
        void CheckFugitiveKittenDeadlineResult(OperationResult kittenDeadlineCheckResult);

        /// <summary>Confirms the subscription before the private view is delivered.</summary>
        /// <param name="operationSubscribeToMatchResult">Subscription confirmation or error key.</param>
        [OperationContract(IsOneWay = true)]
        void SubscribeToMatchResult(OperationResult operationSubscribeToMatchResult);

        /// <summary>Reports whether the requested card placement was accepted.</summary>
        /// <param name="operationPlaceCardResult">Acceptance or rejection of card placement.</param>
        [OperationContract(IsOneWay = true)]
        void PlaceCardResult(OperationResult operationPlaceCardResult);

        /// <summary>Reports whether the requested bid was accepted.</summary>
        /// <param name="operationPlaceBetResult">Acceptance or rejection of the bid.</param>
        [OperationContract(IsOneWay = true)]
        void PlaceBetResult(OperationResult operationPlaceBetResult);

        /// <summary>Reports whether withdrawal from the bid was accepted.</summary>
        /// <param name="operationWithdrawFromBetResult">Acceptance or rejection of withdrawal.</param>
        [OperationContract(IsOneWay = true)]
        void WithdrawFromBetResult(OperationResult operationWithdrawFromBetResult);

        /// <summary>Reports whether the requested reveal was accepted.</summary>
        /// <param name="operationRevealCardResult">Acceptance or rejection of card revelation.</param>
        [OperationContract(IsOneWay = true)]
        void RevealCardResult(OperationResult operationRevealCardResult);

        /// <summary>Reports whether the punishment choice was accepted.</summary>
        /// <param name="operationChoosePunishmentCardResult">Acceptance or rejection of the punishment choice.</param>
        [OperationContract(IsOneWay = true)]
        void ChoosePunishmentCardResult(OperationResult operationChoosePunishmentCardResult);

        /// <summary>Delivers the recipient-specific authoritative view and version.</summary>
        /// <param name="matchView">Private view for the recipient, including its version.</param>
        [OperationContract(IsOneWay = true)]
        void OnMatchViewChanged(MatchView matchView);

        /// <summary>Acknowledges a pulse or reports an invalid session using an explicit result.</summary>
        /// <param name="sequence">Sequence of the pulse being acknowledged.</param>
        /// <param name="heartbeatResult">Explicit acceptance or failure of the pulse.</param>
        [OperationContract(IsOneWay = true)]
        void MatchHeartbeatEcho(int sequence, OperationResult heartbeatResult);
    }
}