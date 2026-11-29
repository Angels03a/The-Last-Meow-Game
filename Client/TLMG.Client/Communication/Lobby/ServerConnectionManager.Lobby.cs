using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager : ILobbyConnection
    {
        public event EventHandler<ServerEventArgs<LobbyRoom>> LobbyRoomChanged
        {
            add { _lobbyRoomState.Changed += value; }
            remove { _lobbyRoomState.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ChangeCardsPerPlayerResultReceived
        {
            add { _lobbySettingsConnection.ChangeCardsPerPlayerResultReceived += value; }
            remove { _lobbySettingsConnection.ChangeCardsPerPlayerResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ReadinessResultReceived
        {
            add { _lobbySettingsConnection.ReadinessResultReceived += value; }
            remove { _lobbySettingsConnection.ReadinessResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationRequestMatchStartResult>> MatchStartResultReceived
        {
            add { _lobbySettingsConnection.MatchStartResultReceived += value; }
            remove { _lobbySettingsConnection.MatchStartResultReceived -= value; }
        }

        public event EventHandler CountdownChanged
        {
            add { Countdown.Changed += value; }
            remove { Countdown.Changed -= value; }
        }

        public LobbyCountdown Countdown { get { return _lobbyRoomState.Countdown; } }

        public bool IsCountdownVisible => Countdown.IsVisible;

        public int CountdownSecondsRemaining => Countdown.SecondsRemaining;

        public bool ChangeCardsPerPlayer(int cardsPerPlayerCount)
        {
            bool wasSent = _lobbySettingsConnection.ChangeCardsPerPlayer(cardsPerPlayerCount);

            return wasSent;
        }

        public bool ChangePlayerReadiness(bool isReadyToStartMatch)
        {
            bool wasSent = _lobbySettingsConnection.ChangePlayerReadiness(isReadyToStartMatch);

            return wasSent;
        }
    }
}