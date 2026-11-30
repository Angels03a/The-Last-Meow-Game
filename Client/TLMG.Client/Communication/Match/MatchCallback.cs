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

        public void MatchHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToMatchResult(OperationResult operationSubscribeToMatchResult)
        {
            void DeliverNotification()
            {
                _subscription.NotifyMatchSubscriptionResult(this, operationSubscribeToMatchResult);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void TryCatchFugitiveKittenResult(OperationResult result)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFugitiveKittenResult(this, result, true);
            }

            Dispatch.RunOnInterface(DeliverNotification);
        }

        public void CheckFugitiveKittenDeadlineResult(OperationResult result)
        {
            void DeliverNotification()
            {
                Notifications.NotifyFugitiveKittenResult(this, result, false);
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