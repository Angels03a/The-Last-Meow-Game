using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class MatchCallback : MatchActionCallback, IMatchManagerCallback, IHeartbeatCallback
    {
        private readonly HeartbeatConnections _heartbeat;
        private readonly MatchSubscription _subscription;

        internal MatchCallback(ChannelNotifications dispatch, MatchActionNotifications notifications,
            HeartbeatConnections heartbeat, MatchSubscription subscription) : base(dispatch, notifications)
        {
            _heartbeat = heartbeat;
            _subscription = subscription;
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void MatchHeartbeatEcho(int sequence, OperationResult heartbeatResult)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, heartbeatResult);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToMatchResult(OperationResult subscriptionResult)
        {
            void DeliverNotification()
            {
                _subscription.NotifyMatchSubscriptionResult(this, subscriptionResult);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void TryCatchFugitiveKittenResult(OperationResult catchResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFugitiveKittenResult(this, catchResult, true);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void CheckFugitiveKittenDeadlineResult(OperationResult deadlineResult)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFugitiveKittenResult(this, deadlineResult, false);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void OnMatchViewChanged(MatchView matchView)
        {
            void DeliverNotification()
            {
                _subscription.NotifyMatchViewReceived(this, matchView);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }
    }
}