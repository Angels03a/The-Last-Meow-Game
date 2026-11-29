using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    public abstract class MatchActionCallback
    {
        internal MatchActionCallback(ServerConnectionManager connection)
        {
            Connection = connection;
        }

        internal ServerConnectionManager Connection { get; }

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
                Connection.MatchNotifications.NotifyMatchActionResult(this, result);
            }

            Connection.RunOnInterface(DeliverNotification);
        }
    }
}