using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Lobby
{
    public partial class LobbyService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyService));

        private static readonly Dictionary<LobbyChangeStatus, string> _errorKeysByStatus =
            new Dictionary<LobbyChangeStatus, string>
            {
                { LobbyChangeStatus.InvalidSession, ErrorKeys.Common.InvalidSession },
                { LobbyChangeStatus.AlreadyInRoom, ErrorKeys.Lobby.AlreadyInRoom },
                { LobbyChangeStatus.NotAuthorized, ErrorKeys.Lobby.CannotJoinRoom },
                { LobbyChangeStatus.RoomFull, ErrorKeys.Common.RoomFull },
                { LobbyChangeStatus.NotInRoom, ErrorKeys.Lobby.NotInRoom },
                { LobbyChangeStatus.MatchAlreadyStarted, ErrorKeys.Lobby.MatchAlreadyStarted },
                { LobbyChangeStatus.MatchStartPersistenceFailed, ErrorKeys.Common.Unexpected },
                { LobbyChangeStatus.DataFailure, ErrorKeys.Common.Unexpected }
            };

        private readonly ILobbyRegistry _sessionRegistry;
        private readonly ISessionAuthorizer _sessionAuthorizer;
        private readonly IMatchStartCoordinator _matchStartCoordinator;

        public LobbyService(ILobbyRegistry sessionRegistry, ISessionAuthorizer sessionAuthorizer,
            IMatchStartCoordinator matchStartCoordinator)
        {
            _sessionRegistry = sessionRegistry;
            _sessionAuthorizer = sessionAuthorizer;
            _matchStartCoordinator = matchStartCoordinator;
        }

        public ResultWithNotification<LobbyRoomTransition> CreateRoom(
            SessionChannelCaller caller,
            ILobbyManagerCallback lobbyCallback)
        {
            LobbyRoomTransition roomResult = new LobbyRoomTransition();
            SessionAuthorization authorization = _sessionAuthorizer.Authorize(
                caller.SessionToken, SystemPermission.CreateRoom);

            if (authorization.Status == AuthorizationStatus.Granted)
            {
                LobbyMembershipChange change = _sessionRegistry.CreateRoom(caller, lobbyCallback);
                ApplyRoomOutcome(roomResult, change, false);

                if (roomResult.IsSuccess)
                {
                    _log.InfoFormat("El jugador {0} creó la sala {1}.", change.UserId, change.RoomId);
                    _matchStartCoordinator.ReconcileCancelledStarts();
                }
                else
                {
                    LogRejectedRoomOutcome("crear una sala", change, change.RoomId);
                }
            }
            else
            {
                roomResult.IsSuccess = false;
                roomResult.ErrorKey = authorization.ErrorKey;
                _log.WarnFormat("Se rechazó crear una sala del jugador {0}: {1}.",
                    authorization.UserId, authorization.Status);
            }

            ResultWithNotification<LobbyRoomTransition> createRoomResult =
                new ResultWithNotification<LobbyRoomTransition>(roomResult);

            return createRoomResult;
        }

        public ResultWithNotification<LobbyRoomTransition> EnterLobby(
            SessionChannelCaller caller,
            int roomId,
            ILobbyManagerCallback lobbyCallback)
        {
            LobbyMembershipChange change = _sessionRegistry.EnterRoom(caller, roomId, lobbyCallback);
            LobbyRoomTransition roomResult = new LobbyRoomTransition();
            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            ApplyRoomOutcome(roomResult, change, false);

            if (roomResult.IsSuccess)
            {
                notifications = SessionNotificationHelper.CreateRoomNotifications(change);
                _log.InfoFormat("El jugador {0} entró a la sala {1}.", change.UserId, roomId);

                if (!roomResult.Room.MatchId.HasValue)
                {
                    _matchStartCoordinator.ReconcileCancelledStarts();
                }
            }
            else
            {
                LogRejectedRoomOutcome("entrar a una sala", change, roomId);
            }

            ResultWithNotification<LobbyRoomTransition> enterLobbyResult =
                new ResultWithNotification<LobbyRoomTransition>(roomResult, notifications);

            return enterLobbyResult;
        }

        public ResultWithNotification<OperationResult> LeaveLobby(string sessionToken)
        {
            IReadOnlyList<MatchViewDelivery> matchViewDeliveries;
            LobbyMembershipChange change = _sessionRegistry.LeaveRoom(sessionToken, out matchViewDeliveries);
            OperationResult leaveResult = new OperationResult();
            List<Action> notifications = new List<Action>();

            if (change.Status == LobbyChangeStatus.Applied)
            {
                notifications.AddRange(SessionNotificationHelper.CreateRoomNotifications(change));
                leaveResult.IsSuccess = true;
                leaveResult.ErrorKey = string.Empty;
                _log.InfoFormat("El jugador {0} salió de la sala {1}.", change.UserId, change.RoomId);
                LogMatchExit(change);

                if (!change.HasLeftAuthorizedMatch)
                {
                    _matchStartCoordinator.ReconcileCancelledStarts();
                }
            }
            else if (change.Status == LobbyChangeStatus.NotInRoom)
            {
                leaveResult.IsSuccess = true;
                leaveResult.ErrorKey = string.Empty;
            }
            else
            {
                ApplyOutcome(leaveResult, change);
                LogRejectedOperation("salir de una sala", change, change.RoomId);
            }

            notifications.AddRange(SessionNotificationHelper.CreateMatchViewNotifications(matchViewDeliveries));
            ResultWithNotification<OperationResult> leaveLobbyResult =
                new ResultWithNotification<OperationResult>(leaveResult, notifications.AsReadOnly());

            return leaveLobbyResult;
        }

        private static void LogMatchExit(LobbyMembershipChange change)
        {
            if (change.HasLeftAuthorizedMatch)
            {
                _log.InfoFormat("El jugador {0} salió voluntariamente de la partida de la sala {1}.",
                    change.UserId, change.RoomId);
            }
        }

        public IReadOnlyList<Action> LeaveLobbyByChannel(string channelId)
        {
            LobbyMembershipChange change = _sessionRegistry.LeaveRoomByChannel(channelId);
            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            if (change.Status == LobbyChangeStatus.Applied)
            {
                notifications = SessionNotificationHelper.CreateRoomNotifications(change);
                _log.InfoFormat("El jugador {0} salió de la sala {1} porque su canal de lobby terminó.",
                    change.UserId, change.RoomId);
                SessionNotificationHelper.LogMatchLeftUntouched(change);
                _matchStartCoordinator.ReconcileCancelledStarts();
            }

            return notifications;
        }

        private static string ResolveErrorKey(LobbyChangeStatus status)
        {
            string errorKey;

            if (!_errorKeysByStatus.TryGetValue(status, out errorKey))
            {
                errorKey = ErrorKeys.Common.Unexpected;
            }

            return errorKey;
        }

        private static LobbyMembershipChange CreateInvalidSessionChange()
        {
            LobbyMembershipChange change = LobbyMembershipChange.CreateRejected(
                LobbyChangeStatus.InvalidSession, LobbyMembershipChange.NoUserId);

            return change;
        }

        private static void ApplyRoomOutcome(LobbyRoomTransition result, LobbyMembershipChange change,
            bool isRejectedRoomIncluded)
        {
            ApplyOutcome(result, change);
            result.Room = null;

            if ((result.IsSuccess || isRejectedRoomIncluded) && change.Room != null)
            {
                result.Room = LobbyRoomHelper.ConvertToLobbyRoom(change.Room);
            }

            if (result.IsSuccess && result.Room == null)
            {
                result.IsSuccess = false;
                result.ErrorKey = ErrorKeys.Common.Unexpected;
            }
        }

        private static void ApplyOutcome(OperationResult result, LobbyMembershipChange change)
        {
            result.IsSuccess = change.Status == LobbyChangeStatus.Applied;
            result.ErrorKey = string.Empty;

            if (!result.IsSuccess)
            {
                result.ErrorKey = ResolveErrorKey(change.Status);
            }
        }

        private static void LogRejectedRoomOutcome(string operationDescription, LobbyMembershipChange change,
            int requestedRoomId)
        {
            if (change.Status == LobbyChangeStatus.Applied)
            {
                _log.ErrorFormat("No se obtuvo una sala válida al {0}.", operationDescription);
            }
            else
            {
                LogRejectedOperation(operationDescription, change, requestedRoomId);
            }
        }

        private static void LogRejectedOperation(string operationDescription, LobbyMembershipChange change,
            int requestedRoomId)
        {
            _log.WarnFormat("Se rechazó {0} del jugador {1} para la sala {2}: {3}.",
                operationDescription, change.UserId, requestedRoomId, change.Status);
        }
    }
}