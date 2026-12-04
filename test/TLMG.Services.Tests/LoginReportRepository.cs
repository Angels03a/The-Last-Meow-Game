using System;

using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal sealed class LoginReportRepository : IReportRepository
    {
        private readonly PlayerRepositoryStub _players;

        internal LoginReportRepository(PlayerRepositoryStub players)
        {
            _players = players;
        }

        internal int WriteCount { get; private set; }

        internal Func<PlayerReport, ReportWriteStatus> WriteReport { get; set; }

        internal SuspensionLiftStatus? StatusOverride { get; set; }

        public SuspensionLiftStatus LiftExpiredSuspension(int userId, DateTime nowUtc)
        {
            SuspensionLiftStatus status = SuspensionLiftStatus.InvalidEvent;
            if (userId > 0 && nowUtc.Kind == DateTimeKind.Utc)
            {
                status = SuspensionLiftStatus.NotSuspended;
                PlayerCredentials credentials = _players.Credentials;
                bool hasMatchingCredentials = credentials != null && credentials.UserId == userId;

                if (hasMatchingCredentials
                    && credentials.State == ValidationRules.SuspendedUserState)
                {
                    status = SuspensionLiftStatus.DataFailure;
                }
            }

            if (StatusOverride.HasValue)
            {
                status = StatusOverride.Value;
            }

            return status;
        }

        public ReportWriteStatus RegisterPlayerReport(PlayerReport report)
        {
            WriteCount++;
            return WriteReport?.Invoke(report) ?? ReportWriteStatus.DataFailure;
        }
    }
}
