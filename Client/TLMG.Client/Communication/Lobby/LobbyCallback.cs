using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class LobbyCallback : ILobbyManagerCallback, IHeartbeatCallback
    {
        private readonly ChannelNotifications _dispatch;
        private readonly HeartbeatConnections _heartbeat;
        private readonly LobbySettingsConnection _settings;
        private readonly LobbyMembershipNotifications _membership;
        private readonly LobbyRoomState _roomState;
        private readonly LobbyLifecycle _lifecycle;

        internal LobbyCallback(ChannelNotifications dispatch, HeartbeatConnections heartbeat,
            LobbySettingsConnection settings, LobbyMembershipNotifications membership,
            LobbyRoomState roomState, LobbyLifecycle lifecycle)
        {
            _dispatch = dispatch;
            _heartbeat = heartbeat;
            _settings = settings;
            _membership = membership;
            _roomState = roomState;
            _lifecycle = lifecycle;
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void LobbyHeartbeatEcho(int sequence, OperationResult heartbeatResult)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, heartbeatResult);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void ChangeCardsPerPlayerResult(LobbyRoomTransition cardsPerPlayerTransition)
        {
            void DeliverNotification()
            {
                _settings.NotifyCardsPerPlayerResult(cardsPerPlayerTransition);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void CreateRoomResult(LobbyRoomTransition roomCreation)
        {
            void DeliverNotification()
            {
                _membership.NotifyCreateRoomResultReceived(roomCreation);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void EnterLobbyResult(LobbyRoomTransition lobbyEntry)
        {
            void DeliverNotification()
            {
                _membership.NotifyEnterLobbyResultReceived(lobbyEntry);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void LeaveLobbyResult(OperationResult lobbyDeparture)
        {
            void DeliverNotification()
            {
                _membership.NotifyLeaveLobbyResultReceived(lobbyDeparture);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnPlayerExpelled(int roomId)
        {
            void DeliverNotification()
            {
                _lifecycle.NotifyPlayerExpelled(this, roomId);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void OnLobbyRoomChanged(LobbyRoom lobbyRoom)
        {
            void DeliverNotification()
            {
                _roomState.NotifyRoomChanged(lobbyRoom);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void ChangePlayerReadinessResult(LobbyRoomTransition readinessTransition)
        {
            void DeliverNotification()
            {
                _settings.NotifyReadinessResult(readinessTransition);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void RequestMatchStartResult(MatchStartAuthorization matchStartAuthorization)
        {
            void DeliverNotification()
            {
                _settings.NotifyMatchStartResult(matchStartAuthorization);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}