using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager : ILobbyConnection
    {
        public event EventHandler CountdownChanged
        {
            add { Countdown.Changed += value; }
            remove { Countdown.Changed -= value; }
        }

        public bool IsCountdownVisible => Countdown.IsVisible;

        public int CountdownSecondsRemaining => Countdown.SecondsRemaining;

        public bool ChangeCardsPerPlayer(int cardsPerPlayerCount)
        {
            bool wasChangeCardsPerPlayerSent = false;
            bool hasLobbyChannel = CurrentRoom != null && _lobbyChannel.IsAvailable;

            if (hasLobbyChannel)
            {
                OperationChangeCardsPerPlayerRequest changeCardsPerPlayerRequest =
                    new OperationChangeCardsPerPlayerRequest
                    {
                        RoomId = CurrentRoom.RoomId,
                        CardsPerPlayerCount = cardsPerPlayerCount
                    };

                void SendCardsPerPlayer()
                {
                    _lobbyChannel.Client.ChangeCardsPerPlayer(_sessionToken, changeCardsPerPlayerRequest);
                }

                wasChangeCardsPerPlayerSent = TrySend(
                    SendCardsPerPlayer,
                    "cambiar las cartas por jugador", CloseLobbyChannel);
            }

            return wasChangeCardsPerPlayerSent;
        }
    }
}