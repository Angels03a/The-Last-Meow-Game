using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbySettingsConnection
    {
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private readonly object _eventSender;
        private readonly SessionState _session;
        private readonly LobbyLifecycle _lifecycle;
        private readonly LobbyChannel _channel;
        private readonly LobbyRoomState _roomState;

        internal LobbySettingsConnection(object eventSender, SessionState session, LobbyChannel channel,
            LobbyRoomState roomState, LobbyLifecycle lifecycle)
        {
            _eventSender = eventSender;
            _session = session;
            _lifecycle = lifecycle;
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

                void SendSettings(LobbyManagerClient client)
                {
                    client.ChangeCardsPerPlayer(_session.SessionToken, request);
                }

                void SendCardsPerPlayer()
                {
                    _channel.SendSettings(SendSettings);
                }

                wasSent = ConnectionSender.TrySend(SendCardsPerPlayer,
                    "cambiar las cartas por jugador", _lifecycle.Close);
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

                void SendSettings(LobbyManagerClient client)
                {
                    client.ChangePlayerReadiness(_session.SessionToken, request);
                }

                void SendReadiness()
                {
                    _channel.SendSettings(SendSettings);
                }

                wasSent = ConnectionSender.TrySend(SendReadiness,
                    "cambiar el estado Listo", _lifecycle.Close);
            }

            return wasSent;
        }

        internal void NotifyCardsPerPlayerResult(OperationLobbyRoomResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            if (result.Room != null)
            {
                _roomState.NotifyRoomChanged(result.Room);
            }

            ChangeCardsPerPlayerResultReceived?.Invoke(_eventSender,
                new ServerEventArgs<OperationLobbyRoomResult>(result));
        }

        internal void NotifyReadinessResult(OperationLobbyRoomResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            _roomState.NotifyRoomChanged(result.Room);
            ReadinessResultReceived?.Invoke(_eventSender, new ServerEventArgs<OperationLobbyRoomResult>(result));
        }

        internal void NotifyMatchStartResult(OperationRequestMatchStartResult result)
        {
            result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
            _roomState.NotifyRoomChanged(result.Room);
            _roomState.Countdown.ApplyMatchStartResult(result);
            MatchStartResultReceived?.Invoke(_eventSender,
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

                void SendSettings(LobbyManagerClient client)
                {
                    client.RequestMatchStart(_session.SessionToken, request);
                }

                void SendMatchStart()
                {
                    _channel.SendSettings(SendSettings);
                }

                ConnectionSender.TrySend(SendMatchStart,
                    "solicitar el inicio autorizado de partida", _lifecycle.Close);
            }
        }
    }
}