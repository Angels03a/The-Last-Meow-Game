using TLMG.Contracts.DataContracts;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Lobby
{
    public partial class LobbyService
    {
        private const int LobbyStartCheckRetrySeconds = 1;
        private const int ZeroCount = 0;

        public ResultWithNotification<LobbyRoomTransition> ChangePlayerReadiness(
            SessionChannelCaller caller,
            PlayerReadinessChange readinessChange)
        {
            LobbyMembershipChange change;
            int requestedRoomId = LobbyMembershipChange.NoRoomId;

            if (readinessChange == null)
            {
                change = CreateInvalidSessionChange();
            }
            else
            {
                requestedRoomId = readinessChange.RoomId;
                change = _sessionRegistry.ChangePlayerReadiness(caller, requestedRoomId, readinessChange.IsReady);
            }

            LobbyRoomTransition roomResult = new LobbyRoomTransition();
            ApplyRoomOutcome(roomResult, change, true);

            if (roomResult.IsSuccess)
            {
                _matchStartCoordinator.ReconcileCancelledStarts();
            }
            else
            {
                LogRejectedRoomOutcome("cambiar el estado de preparación", change, requestedRoomId);
            }

            ResultWithNotification<LobbyRoomTransition> readinessResult =
                new ResultWithNotification<LobbyRoomTransition>(
                    roomResult, SessionNotificationHelper.CreateRoomNotifications(change));

            return readinessResult;
        }

        public ResultWithNotification<MatchStartAuthorization> RequestMatchStart(
            SessionChannelCaller caller,
            MatchStartConfirmation matchStartRequest)
        {
            LobbyMembershipChange change;
            int requestedRoomId = LobbyMembershipChange.NoRoomId;

            if (matchStartRequest == null)
            {
                change = CreateInvalidSessionChange();
            }
            else
            {
                requestedRoomId = matchStartRequest.RoomId;
                change = _matchStartCoordinator.RequestMatchStart(
                    caller, requestedRoomId, matchStartRequest.CountdownId);
            }

            MatchStartAuthorization authorization = new MatchStartAuthorization();
            ApplyRoomOutcome(authorization, change, true);

            if (authorization.Room != null && authorization.Room.CountdownEndsAtUtc.HasValue)
            {
                authorization.RetryAfterSeconds = LobbyStartCheckRetrySeconds;
            }

            if (!authorization.IsSuccess)
            {
                LogRejectedRoomOutcome("solicitar el inicio de la partida", change, requestedRoomId);
            }
            else if (authorization.Room.MatchId.HasValue && change.RecipientCallbacks.Count > ZeroCount)
            {
                _log.InfoFormat(
                    "El jugador {0} autorizó la partida {1} en la sala {2} con {3} cartas y {4} jugadores.",
                    change.UserId, authorization.Room.MatchId, change.RoomId,
                    authorization.Room.CardsPerPlayerCount, authorization.Room.Players.Count);
            }

            ResultWithNotification<MatchStartAuthorization> matchStartResult =
                new ResultWithNotification<MatchStartAuthorization>(
                    authorization, SessionNotificationHelper.CreateRoomNotifications(change));

            return matchStartResult;
        }
    }
}