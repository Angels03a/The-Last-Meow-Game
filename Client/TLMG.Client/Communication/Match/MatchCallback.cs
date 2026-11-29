using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class MatchCallback : MatchActionCallback, IMatchManagerCallback, IHeartbeatCallback
    {
        internal MatchCallback(ServerConnectionManager connection) : base(connection)
        {
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void MatchHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                Connection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            Connection.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToMatchResult(OperationResult operationSubscribeToMatchResult)
        {
            void DeliverNotification()
            {
                Connection.MatchSubscription.NotifyMatchSubscriptionResult(this, operationSubscribeToMatchResult);
            }

            Connection.RunOnInterface(DeliverNotification);
        }

        public void TryCatchFugitiveKittenResult(OperationResult result)
        {
            void DeliverNotification()
            {
                Connection.MatchNotifications.NotifyFugitiveKittenResult(this, result, true);
            }

            Connection.RunOnInterface(DeliverNotification);
        }

        public void CheckFugitiveKittenDeadlineResult(OperationResult result)
        {
            void DeliverNotification()
            {
                Connection.MatchNotifications.NotifyFugitiveKittenResult(this, result, false);
            }

            Connection.RunOnInterface(DeliverNotification);
        }

        public void OnMatchViewChanged(MatchView matchView)
        {
            void DeliverNotification()
            {
                Connection.MatchSubscription.NotifyMatchViewReceived(this, matchView);
            }

            Connection.RunOnInterface(DeliverNotification);
        }
    }
}