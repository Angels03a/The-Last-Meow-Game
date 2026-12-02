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
            CardsPerPlayerChange operationChangeCardsPerPlayerRequest)
        {
            LobbyRoomTransition operationChangeCardsPerPlayerResult =
                new LobbyRoomTransition();

            ResultWithNotification<LobbyRoomTransition> changeCardsPerPlayerResult;
            string validationErrorKey = ValidateCardsPerPlayerRequest(operationChangeCardsPerPlayerRequest);

            if (validationErrorKey == null)
            {
                LobbyMembershipChange lobbyMembershipChange = _sessionRegistry.ChangeCardsPerPlayer(
                    caller, operationChangeCardsPerPlayerRequest.RoomId, operationChangeCardsPerPlayerRequest.CardsPerPlayerCount);

                operationChangeCardsPerPlayerResult = CreateChangeCardsPerPlayerResult(
                    lobbyMembershipChange, operationChangeCardsPerPlayerRequest);

                changeCardsPerPlayerResult = new ResultWithNotification<LobbyRoomTransition>(
                    operationChangeCardsPerPlayerResult,
                    SessionNotificationHelper.CreateRoomNotifications(lobbyMembershipChange));
            }
            else
            {
                operationChangeCardsPerPlayerResult.ErrorKey = validationErrorKey;
                changeCardsPerPlayerResult =
                    new ResultWithNotification<LobbyRoomTransition>(operationChangeCardsPerPlayerResult);
            }

            return changeCardsPerPlayerResult;
        }

        private static string ValidateCardsPerPlayerRequest(CardsPerPlayerChange operationChangeCardsPerPlayerRequest)
        {
            string errorKey;

            if (operationChangeCardsPerPlayerRequest == null)
            {
                errorKey = ErrorKeys.Common.InvalidSession;
                _log.Warn("Se rechazó cambiar las cartas por jugador: la petición llegó vacía.");
            }
            else
            {
                errorKey = CardsPerPlayerValidator.ValidateCardsPerPlayerCount(operationChangeCardsPerPlayerRequest.CardsPerPlayerCount);

                if (errorKey != null)
                {
                    _log.WarnFormat(
                        "Se rechazó cambiar las cartas por jugador de la sala {0}: el valor {1} no es válido.",
                        operationChangeCardsPerPlayerRequest.RoomId,
                        operationChangeCardsPerPlayerRequest.CardsPerPlayerCount);
                }
            }

            return errorKey;
        }

        private static LobbyRoomTransition CreateChangeCardsPerPlayerResult(
            LobbyMembershipChange lobbyMembershipChange,
            CardsPerPlayerChange operationChangeCardsPlayerRequest)
        {
            LobbyRoomTransition operationChangeCardsPerPlayerResult =
                new LobbyRoomTransition();
            ApplyOutcome(operationChangeCardsPerPlayerResult, lobbyMembershipChange);

            if (operationChangeCardsPerPlayerResult.IsSuccess)
            {
                _log.InfoFormat(
                    "El jugador {0} cambió las cartas por jugador de la sala {1} a {2}.",
                    lobbyMembershipChange.UserId,
                    operationChangeCardsPlayerRequest.RoomId,
                    operationChangeCardsPlayerRequest.CardsPerPlayerCount);
            }
            else
            {
                LogRejectedOperation("cambiar las cartas por jugador", lobbyMembershipChange, operationChangeCardsPlayerRequest.RoomId);
            }

            operationChangeCardsPerPlayerResult.Room = ConvertRoomOrNull(lobbyMembershipChange);

            return operationChangeCardsPerPlayerResult;
        }
    }
}