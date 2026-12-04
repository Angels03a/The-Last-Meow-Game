using System;
using System.Collections.Generic;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Helpers;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry : IReportSessionAccess
    {
        public OperationResult PrepareReport(string sessionToken, PlayerReport report, out DateTime operationTimeUtc)
        {
            operationTimeUtc = _readUtcNow();
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };

            bool hasSessionAndUtcTime = PlayerExit.IsUtc(operationTimeUtc) && !string.IsNullOrEmpty(sessionToken);

            if (hasSessionAndUtcTime && report != null)
            {
                lock (_sessionsLock)
                {
                    bool isEligible = TryPrepareReportInLock(sessionToken, report);
                    result = CreateOperationResult(isEligible, ErrorKeys.Lobby.ReportTargetUnavailable);
                }
            }

            return result;
        }

        public IReadOnlyList<Action> RevokeSanctionedSession(int userId, DateTime operationTimeUtc)
        {
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            SessionEnd sessionEnd = null;
            bool wasRevoked = false;

            lock (_sessionsLock)
            {
                string sessionToken;
                PlayerSession session;
                if (PlayerExit.IsUtc(operationTimeUtc) && _tokensByUserId.TryGetValue(userId, out sessionToken)
                    && _sessionsByToken.TryGetValue(sessionToken, out session))
                {
                    sessionEnd = EndSessionInLock(session, RoomExitCause.Sanctioned, operationTimeUtc);
                    wasRevoked = true;
                }
            }

            if (wasRevoked)
            {
                PersistPendingMatchFinalizations();
                notifications = SessionNotificationHelper.CreateRevokedSessionNotifications(sessionEnd);
                _log.InfoFormat("Se revocó la sesión del jugador sancionado {0}.", userId);
            }

            return notifications;
        }

        private bool TryPrepareReportInLock(string sessionToken, PlayerReport report)
        {
            bool wasPrepared = false;
            PlayerSession reporter;
            LobbyStartState roomState;

            if (_sessionsByToken.TryGetValue(sessionToken, out reporter)
                && CanReportTargetInLock(reporter, report.ReportedUserId)
                && TryFindSharedReportRoomInLock(reporter.UserId, report.ReportedUserId, out roomState))
            {
                report.ReporterUserId = reporter.UserId;
                report.RoomScopeId = roomState.RoomScopeId;
                report.MatchId = roomState.MatchId;
                wasPrepared = true;
            }

            return wasPrepared;
        }

        private bool CanReportTargetInLock(PlayerSession reporter, int targetUserId)
        {
            bool canReport = reporter.IsRegistered && reporter.UserId != targetUserId
                && IsRegisteredReportTargetInLock(targetUserId);

            return canReport;
        }

        private bool TryFindSharedReportRoomInLock(int reporterUserId, int targetUserId,
            out LobbyStartState roomState)
        {
            roomState = null;
            int reporterRoomId;
            int targetRoomId;
            bool isSharedRoomFound = _roomIdsByUserId.TryGetValue(reporterUserId, out reporterRoomId)
                && _roomIdsByUserId.TryGetValue(targetUserId, out targetRoomId)
                && reporterRoomId == targetRoomId;

            if (isSharedRoomFound)
            {
                isSharedRoomFound = _startsByRoomId.TryGetValue(reporterRoomId, out roomState)
                    && roomState.RoomScopeId != Guid.Empty;
            }

            return isSharedRoomFound;
        }

        private bool IsRegisteredReportTargetInLock(int targetUserId)
        {
            string targetToken;
            PlayerSession target;
            bool isRegistered = _tokensByUserId.TryGetValue(targetUserId, out targetToken)
                && _sessionsByToken.TryGetValue(targetToken, out target) && target.IsRegistered;

            return isRegistered;
        }
    }
}
