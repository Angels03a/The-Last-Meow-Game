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

        public void LobbyHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _heartbeat.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            _dispatch.RunOnInterface(DeliverNotification);
        }

        public void ChangeCardsPerPlayerResult(OperationLobbyRoomResult result)
        {
            void DeliverNotification()
            {
                _settings.NotifyCardsPerPlayerResult(result);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void CreateRoomResult(OperationLobbyRoomResult operationCreateRoomResult)
        {
            void DeliverNotification()
            {
                _membership.NotifyCreateRoomResultReceived(operationCreateRoomResult);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void EnterLobbyResult(OperationLobbyRoomResult operationEnterLobbyResult)
        {
            void DeliverNotification()
            {
                _membership.NotifyEnterLobbyResultReceived(operationEnterLobbyResult);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void LeaveLobbyResult(OperationResult operationLeaveLobbyResult)
        {
            void DeliverNotification()
            {
                _membership.NotifyLeaveLobbyResultReceived(operationLeaveLobbyResult);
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

        public void ChangePlayerReadinessResult(OperationLobbyRoomResult changePlayerReadinessResult)
        {
            void DeliverNotification()
            {
                _settings.NotifyReadinessResult(changePlayerReadinessResult);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void RequestMatchStartResult(OperationRequestMatchStartResult result)
        {
            void DeliverNotification()
            {
                _settings.NotifyMatchStartResult(result);
            }

            _dispatch.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}