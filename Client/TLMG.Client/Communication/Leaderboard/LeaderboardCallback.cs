using System;
using System.ServiceModel;
using System.Windows.Threading;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class LeaderboardCallback : ILeaderboardManagerCallback
    {
        private readonly Dispatcher _interfaceDispatcher;
        private readonly Action<LeaderboardCallback, OperationGetLeaderboardResult> _receiveResult;

        internal LeaderboardCallback(Dispatcher interfaceDispatcher,
            Action<LeaderboardCallback, OperationGetLeaderboardResult> receiveResult)
        {
            _interfaceDispatcher = interfaceDispatcher;
            _receiveResult = receiveResult;
        }

        public void GetLeaderboardResult(OperationGetLeaderboardResult operationGetLeaderboardResult)
        {
            void DeliverNotification()
            {
                _receiveResult(this, operationGetLeaderboardResult);
            }

            _interfaceDispatcher.BeginInvoke(new Action(DeliverNotification));
        }
    }
}