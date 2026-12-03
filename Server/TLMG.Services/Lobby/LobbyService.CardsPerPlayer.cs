using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Validators;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Lobby
{
    public partial class LobbyService
    {
        public ResultWithNotification<LobbyRoomTransition> ChangeCardsPerPlayer(
            SessionChannelCaller caller,
            CardsPerPlayerChange cardsPerPlayerChange)
        {
            LobbyRoomTransition roomResult = new LobbyRoomTransition();
            ResultWithNotification<LobbyRoomTransition> changeCardsResult;
            string validationErrorKey;
            bool isValid = TryValidateCardsPerPlayerRequest(cardsPerPlayerChange, out validationErrorKey);

            if (isValid)
            {
                LobbyMembershipChange change = _sessionRegistry.ChangeCardsPerPlayer(
                    caller, cardsPerPlayerChange.RoomId, cardsPerPlayerChange.CardsPerPlayerCount);
                ApplyRoomOutcome(roomResult, change, true);

                if (roomResult.IsSuccess)
                {
                    _log.InfoFormat("El jugador {0} cambió las cartas por jugador de la sala {1} a {2}.",
                        change.UserId, cardsPerPlayerChange.RoomId, cardsPerPlayerChange.CardsPerPlayerCount);
                }
                else
                {
                    LogRejectedRoomOutcome("cambiar las cartas por jugador", change, cardsPerPlayerChange.RoomId);
                }

                changeCardsResult = new ResultWithNotification<LobbyRoomTransition>(
                    roomResult, SessionNotificationHelper.CreateRoomNotifications(change));
            }
            else
            {
                roomResult.IsSuccess = false;
                roomResult.ErrorKey = validationErrorKey;
                changeCardsResult = new ResultWithNotification<LobbyRoomTransition>(roomResult);
            }

            return changeCardsResult;
        }

        private static bool TryValidateCardsPerPlayerRequest(CardsPerPlayerChange cardsPerPlayerChange,
            out string errorKey)
        {
            bool isValid = false;
            errorKey = ErrorKeys.Common.InvalidSession;

            if (cardsPerPlayerChange == null)
            {
                _log.Warn("Se rechazó cambiar las cartas por jugador: la petición llegó vacía.");
            }
            else
            {
                isValid = CardsPerPlayerValidator.TryValidateCardsPerPlayerCount(
                    cardsPerPlayerChange.CardsPerPlayerCount, out errorKey);

                if (!isValid)
                {
                    _log.WarnFormat(
                        "Se rechazó cambiar las cartas por jugador de la sala {0}: el valor {1} no es válido.",
                        cardsPerPlayerChange.RoomId, cardsPerPlayerChange.CardsPerPlayerCount);
                }
            }

            return isValid;
        }
    }
}