using System;

namespace TLMG.Domain.Repositories
{
    /// <summary>
    /// Persists reports and resolves account sanctions through atomic database operations.
    /// </summary>
    public interface IReportRepository
    {
        /// <summary>
        /// Registers an authorized report and applies any resulting sanction in the same transaction.
        /// </summary>
        /// <param name="report">Authorized report against the target account.</param>
        /// <returns>Outcome of the write.</returns>
        ReportWriteStatus RegisterPlayerReport(PlayerReport report);

        /// <summary>
        /// Restores an account only if its temporary suspension has expired; permanent bans are preserved.
        /// </summary>
        /// <param name="userId">Suspended account.</param>
        /// <param name="nowUtc">Current UTC instant used to check the expiration.</param>
        /// <returns>Outcome of the lift.</returns>
        SuspensionLiftStatus LiftExpiredSuspension(int userId, DateTime nowUtc);
    }
}
