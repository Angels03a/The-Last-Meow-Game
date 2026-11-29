using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class LobbyCallback : ILobbyManagerCallback, IHeartbeatCallback
    {
        private readonly ServerConnectionManager _connection;

        internal LobbyCallback(ServerConnectionManager connection)
        {
            _connection = connection;
        }

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void LobbyHeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _connection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void ChangeCardsPerPlayerResult(OperationLobbyRoomResult result)
        {
            void DeliverNotification()
            {
                _connection.LobbySettings.NotifyCardsPerPlayerResult(result);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void CreateRoomResult(OperationLobbyRoomResult operationCreateRoomResult)
        {
            void DeliverNotification()
            {
                _connection.LobbyMembership.NotifyCreateRoomResultReceived(operationCreateRoomResult);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void EnterLobbyResult(OperationLobbyRoomResult operationEnterLobbyResult)
        {
            void DeliverNotification()
            {
                _connection.LobbyMembership.NotifyEnterLobbyResultReceived(operationEnterLobbyResult);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void LeaveLobbyResult(OperationResult operationLeaveLobbyResult)
        {
            void DeliverNotification()
            {
                _connection.LobbyMembership.NotifyLeaveLobbyResultReceived(operationLeaveLobbyResult);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnPlayerExpelled(int roomId)
        {
            void DeliverNotification()
            {
                _connection.NotifyPlayerExpelled(this, roomId);
            }

            _connection.RunOnInterface(DeliverNotification);
        }

        public void OnLobbyRoomChanged(LobbyRoom lobbyRoom)
        {
            void DeliverNotification()
            {
                _connection.NotifyLobbyRoomChanged(lobbyRoom);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void ChangePlayerReadinessResult(OperationLobbyRoomResult changePlayerReadinessResult)
        {
            void DeliverNotification()
            {
                _connection.LobbySettings.NotifyReadinessResult(changePlayerReadinessResult);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void RequestMatchStartResult(OperationRequestMatchStartResult result)
        {
            void DeliverNotification()
            {
                _connection.LobbySettings.NotifyMatchStartResult(result);
            }

            _connection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}