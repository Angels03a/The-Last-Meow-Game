using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Lobby;
using TLMG.Services.Sessions;

namespace TLMG.Services.Moderation
{
    public sealed class ReportService
    {
        private const int MaximumCommentLength = 300;
        private const string InvalidReportErrorKey = "Moderation_InvalidReportError";
        private const string AlreadyReportedErrorKey = "Moderation_AlreadyReportedError";

        private static readonly ILog _log = LogManager.GetLogger(typeof(ReportService));
        private readonly IReportRepository _reportRepository;
        private readonly IReportSessionAccess _sessionAccess;
        private readonly IMatchStartCoordinator _matchStartCoordinator;

        public ReportService(IReportRepository reportRepository, IReportSessionAccess sessionAccess,
            IMatchStartCoordinator matchStartCoordinator)
        {
            _reportRepository = reportRepository;
            _sessionAccess = sessionAccess;
            _matchStartCoordinator = matchStartCoordinator;
        }

        internal object AccountStateSynchronizationRoot { get; } = new object();

        public ResultWithNotification<OperationResult> ReportPlayer(string sessionToken, ReportSubmission submission)
        {
            OperationResult operation = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };
            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            lock (AccountStateSynchronizationRoot)
            {
                SessionAuthorization authorization = _sessionAccess.Authorize(
                    sessionToken, SystemPermission.ReportPlayer);
                PlayerReport report = new PlayerReport();

                if (authorization.Status != AuthorizationStatus.Granted)
                {
                    operation.ErrorKey = authorization.ErrorKey;
                }
                else if (authorization.UserId <= ValidationRules.NoUserId || !TryReadSubmission(submission, report))
                {
                    operation.ErrorKey = InvalidReportErrorKey;
                }
                else
                {
                    operation = _sessionAccess.PrepareReport(sessionToken, report, out DateTime operationTimeUtc);
                    if (operation.IsSuccess)
                    {
                        operation = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };
                        notifications = RegisterReport(report, operation, operationTimeUtc);
                    }
                }
            }

            ResultWithNotification<OperationResult> completion =
                new ResultWithNotification<OperationResult>(operation, notifications);

            return completion;
        }

        internal SuspensionLiftStatus CheckAccountState(int userId)
        {
            SuspensionLiftStatus status = _reportRepository.LiftExpiredSuspension(userId, DateTime.UtcNow);

            return status;
        }

        private static bool TryReadSubmission(ReportSubmission submission, PlayerReport report)
        {
            bool isValid = false;
            ReportReason reason = ReportReason.Unspecified;
            bool hasTarget = submission != null && submission.TargetUserId > ValidationRules.NoUserId;
            bool hasReason = hasTarget && Enum.TryParse(submission.ReasonCode, false, out reason)
                && Enum.IsDefined(typeof(ReportReason), reason);
            if (hasReason && reason != ReportReason.Unspecified
                && string.Equals(reason.ToString(), submission.ReasonCode, StringComparison.Ordinal))
            {
                string comment = string.Empty;

                if (submission.Comment != null)
                {
                    comment = submission.Comment;
                }

                if (comment.Length <= MaximumCommentLength)
                {
                    report.ReportedUserId = submission.TargetUserId;
                    report.Reason = reason;
                    report.Comment = comment.Trim();
                    isValid = true;
                }
            }

            return isValid;
        }

        private IReadOnlyList<Action> RegisterReport(
            PlayerReport report,
            OperationResult operationRegisterReport,
            DateTime operationTimeUtc)
        {
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            ReportWriteStatus status = _reportRepository.RegisterPlayerReport(report);

            if (IsAcceptedReportStatus(status))
            {
                operationRegisterReport.IsSuccess = true;
                operationRegisterReport.ErrorKey = string.Empty;
                _log.InfoFormat("Reporte registrado del jugador {0} contra el jugador {1}.",
                    report.ReporterUserId, report.ReportedUserId);

                if (IsSanctionReportStatus(status))
                {
                    notifications = _sessionAccess.RevokeSanctionedSession(report.ReportedUserId, operationTimeUtc);
                    _matchStartCoordinator.ReconcileCancelledStarts();
                }
            }
            else
            {
                operationRegisterReport.ErrorKey = FindReportErrorKey(status);
            }

            return notifications;
        }

        private static string FindReportErrorKey(ReportWriteStatus status)
        {
            string errorKey = ErrorKeys.Common.Unexpected;

            if (status == ReportWriteStatus.AlreadyReported)
            {
                errorKey = AlreadyReportedErrorKey;
            }
            else if (status == ReportWriteStatus.InvalidReport)
            {
                errorKey = InvalidReportErrorKey;
            }
            else if (IsTargetUnavailableStatus(status))
            {
                errorKey = ErrorKeys.Lobby.ReportTargetUnavailable;
            }
            else if (status == ReportWriteStatus.ReporterNotActive)
            {
                errorKey = ErrorKeys.Common.PermissionDenied;
            }

            return errorKey;
        }

        private static bool IsAcceptedReportStatus(ReportWriteStatus status)
        {
            return status == ReportWriteStatus.Reported || IsSanctionReportStatus(status);
        }

        private static bool IsSanctionReportStatus(ReportWriteStatus status)
        {
            return status == ReportWriteStatus.Suspended || status == ReportWriteStatus.Banned;
        }

        private static bool IsTargetUnavailableStatus(ReportWriteStatus status)
        {
            bool isTargetUnavailable = status == ReportWriteStatus.TargetNotActive
                || status == ReportWriteStatus.UserNotFound;

            if (!isTargetUnavailable)
            {
                isTargetUnavailable = status == ReportWriteStatus.InvalidMatch;
            }

            return isTargetUnavailable;
        }
    }
}
