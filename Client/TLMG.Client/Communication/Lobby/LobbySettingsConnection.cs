using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbySettingsConnection
    {
        private const string MatchStartUnavailableErrorKey = "Lobby_MatchStartUnavailableError";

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

        internal event EventHandler<ServerEventArgs<LobbyRoomTransition>> ChangeCardsPerPlayerResultReceived;

        internal event EventHandler<ServerEventArgs<LobbyRoomTransition>> ReadinessResultReceived;

        internal event EventHandler<ServerEventArgs<MatchStartAuthorization>> MatchStartResultReceived;

        internal bool ChangeCardsPerPlayer(int cardsPerPlayerCount)
        {
            bool wasSent = false;
            LobbyRoom currentRoom = _roomState.CurrentRoom;

            if (currentRoom != null && _channel.IsAvailable)
            {
                CardsPerPlayerChange request = new CardsPerPlayerChange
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
                PlayerReadinessChange request = new PlayerReadinessChange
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

        internal void NotifyCardsPerPlayerResult(LobbyRoomTransition result)
        {
            result = OperationResultNormalizer.Normalize(result, ErrorMessageHelper.UnexpectedErrorKey);
            if (result.Room != null)
            {
                _roomState.NotifyRoomChanged(result.Room);
            }

            ChangeCardsPerPlayerResultReceived?.Invoke(_eventSender,
                new ServerEventArgs<LobbyRoomTransition>(result));
        }

        internal void NotifyReadinessResult(LobbyRoomTransition result)
        {
            result = OperationResultNormalizer.Normalize(result, ErrorMessageHelper.UnexpectedErrorKey);
            _roomState.NotifyRoomChanged(result.Room);
            ReadinessResultReceived?.Invoke(_eventSender, new ServerEventArgs<LobbyRoomTransition>(result));
        }

        internal void NotifyMatchStartResult(MatchStartAuthorization result)
        {
            result = OperationResultNormalizer.Normalize(result, ErrorMessageHelper.UnexpectedErrorKey);
            _roomState.NotifyRoomChanged(result.Room);
            bool hasExhaustedMatchStart = _roomState.Countdown.ApplyMatchStartResult(result);

            if (hasExhaustedMatchStart)
            {
                result = OperationResultNormalizer.CreateFailure<MatchStartAuthorization>(
                    MatchStartUnavailableErrorKey);
            }

            MatchStartResultReceived?.Invoke(_eventSender,
                new ServerEventArgs<MatchStartAuthorization>(result));
        }

        private void OnCountdownStartRequested(object sender, ServerEventArgs<long> eventArguments)
        {
            LobbyRoom currentRoom = _roomState.CurrentRoom;
            bool hasLobbyChannel = currentRoom != null && _channel.IsAvailable;

            bool hasCurrentCountdown = hasLobbyChannel && currentRoom.CountdownId == eventArguments.Payload;

            if (hasCurrentCountdown && !currentRoom.InGame)
            {
                MatchStartConfirmation request = new MatchStartConfirmation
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

                bool wasSent = ConnectionSender.TrySend(SendMatchStart,
                    "solicitar el inicio autorizado de partida", _lifecycle.Close);
                if (!wasSent && _roomState.Countdown.CountdownId == request.CountdownId)
                {
                    _roomState.Countdown.ResetTimerForMatchStart();
                }
            }
        }
    }
}