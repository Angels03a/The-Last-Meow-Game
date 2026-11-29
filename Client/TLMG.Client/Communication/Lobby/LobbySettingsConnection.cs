using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbySettingsConnection
    {
        private readonly ServerConnectionManager _connection;
        private readonly LobbyChannel _channel;
        private readonly LobbyRoomState _roomState;

        internal LobbySettingsConnection(ServerConnectionManager connection, LobbyChannel channel,
            LobbyRoomState roomState)
        {
            _connection = connection;
            _channel = channel;
            _roomState = roomState;
            _roomState.Countdown.StartRequested += OnCountdownStartRequested;
        }

        internal event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ChangeCardsPerPlayerResultReceived;

        internal event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ReadinessResultReceived;

        internal event EventHandler<ServerEventArgs<OperationRequestMatchStartResult>> MatchStartResultReceived;

        internal bool ChangeCardsPerPlayer(int cardsPerPlayerCount)
        {
            bool wasSent = false;
            LobbyRoom currentRoom = _roomState.CurrentRoom;

            if (currentRoom != null && _channel.IsAvailable)
            {
                OperationChangeCardsPerPlayerRequest request = new OperationChangeCardsPerPlayerRequest
                {
                    RoomId = currentRoom.RoomId,
                    CardsPerPlayerCount = cardsPerPlayerCount
                };

                void SendCardsPerPlayer()
                {
                    _channel.Client.ChangeCardsPerPlayer(_connection.SessionToken, request);
                }

                wasSent = _connection.TrySend(SendCardsPerPlayer,
                    "cambiar las cartas por jugador", _connection.CloseLobbyChannel);
            }

            return wasSent;
        }

        internal bool ChangePlayerReadiness(bool isReadyToStartMatch)
        {
            bool wasSent = false;
            LobbyRoom currentRoom = _roomState.CurrentRoom;

            if (currentRoom != null && _channel.IsAvailable)
            {
                OperationChangePlayerReadinessRequest request = new OperationChangePlayerReadinessRequest
                {
                    RoomId = currentRoom.RoomId,
                    IsReady = isReadyToStartMatch
                };

                void SendReadiness()
                {
                    _channel.Client.ChangePlayerReadiness(_connection.SessionToken, request);
                }

                wasSent = _connection.TrySend(SendReadiness,
                    "cambiar el estado Listo", _connection.CloseLobbyChannel);
            }

            return wasSent;
        }

        internal void NotifyCardsPerPlayerResult(OperationLobbyRoomResult result)
        {
            result = ServerConnectionManager.NormalizeOperationResult(result);
            if (result.Room != null)
            {
                _connection.NotifyLobbyRoomChanged(result.Room);
            }

            ChangeCardsPerPlayerResultReceived?.Invoke(_connection,
                new ServerEventArgs<OperationLobbyRoomResult>(result));
        }

        internal void NotifyReadinessResult(OperationLobbyRoomResult result)
        {
            result = ServerConnectionManager.NormalizeOperationResult(result);
            _connection.NotifyLobbyRoomChanged(result.Room);
            ReadinessResultReceived?.Invoke(_connection, new ServerEventArgs<OperationLobbyRoomResult>(result));
        }

        internal void NotifyMatchStartResult(OperationRequestMatchStartResult result)
        {
            result = ServerConnectionManager.NormalizeOperationResult(result);
            _connection.NotifyLobbyRoomChanged(result.Room);
            _roomState.Countdown.ApplyMatchStartResult(result);
            MatchStartResultReceived?.Invoke(_connection,
                new ServerEventArgs<OperationRequestMatchStartResult>(result));
        }

        private void OnCountdownStartRequested(object sender, ServerEventArgs<long> eventArguments)
        {
            LobbyRoom currentRoom = _roomState.CurrentRoom;
            bool hasLobbyChannel = currentRoom != null && _channel.IsAvailable;

            if (hasLobbyChannel && currentRoom.CountdownId == eventArguments.Payload && !currentRoom.InGame)
            {
                OperationMatchStartRequest request = new OperationMatchStartRequest
                {
                    RoomId = currentRoom.RoomId,
                    CountdownId = eventArguments.Payload
                };

                void SendMatchStart()
                {
                    _channel.Client.RequestMatchStart(_connection.SessionToken, request);
                }

                _connection.TrySend(SendMatchStart,
                    "solicitar el inicio autorizado de partida", _connection.CloseLobbyChannel);
            }
        }
    }
}