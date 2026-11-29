using System.ServiceModel;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ServerCallback : ILeaderboardManagerCallback
    {
        private readonly ServerConnectionManager _serverConnection;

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
    }
}
