using System.ServiceModel;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ServerCallback : IMatchManagerCallback,
        ILeaderboardManagerCallback, IHeartbeatCallback
    {
        private readonly ServerConnectionManager _serverConnection;

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void MatchHeartbeatEcho(int sequence, string errorKey)
        {
            HeartbeatEcho(sequence, errorKey);
        }

        private void HeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        internal ServerCallback(ServerConnectionManager serverConnection)
        {
            _serverConnection = serverConnection;
        }

        public void GetLeaderboardResult(OperationGetLeaderboardResult operationGetLeaderboardResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyLeaderboardResultReceived(this, operationGetLeaderboardResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToMatchResult(OperationResult operationSubscribeToMatchResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchSubscriptionResult(this, operationSubscribeToMatchResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void TryCatchFugitiveKittenResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyFugitiveKittenResult(this, result, true);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void CheckFugitiveKittenDeadlineResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyFugitiveKittenResult(this, result, false);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void PlaceCardResult(OperationResult operationPlaceCardResult)
        {
            DispatchMatchActionResult(operationPlaceCardResult);
        }

        public void PlaceBetResult(OperationResult operationPlaceBetResult)
        {
            DispatchMatchActionResult(operationPlaceBetResult);
        }

        public void WithdrawFromBetResult(OperationResult operationWithdrawFromBetResult)
        {
            DispatchMatchActionResult(operationWithdrawFromBetResult);
        }

        public void RevealCardResult(OperationResult operationRevealCardResult)
        {
            DispatchMatchActionResult(operationRevealCardResult);
        }

        public void ChoosePunishmentCardResult(OperationResult operationChoosePunishmentCardResult)
        {
            DispatchMatchActionResult(operationChoosePunishmentCardResult);
        }

        private void DispatchMatchActionResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchActionResult(this, result);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void OnMatchViewChanged(MatchView matchView)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchViewReceived(this, matchView);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }
    }
}