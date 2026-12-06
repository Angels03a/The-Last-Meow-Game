using System;
using System.Collections.Generic;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Sessions
{
    /// <summary>
    /// Verifies report eligibility against authoritative session state and revokes sanctioned sessions.
    /// </summary>
    public interface IReportSessionAccess : ISessionAuthorizer
    {
        /// <summary>Completes the report identity and scope only while both registered players share a room.</summary>
        /// <param name="sessionToken">Current token of the reporting player.</param>
        /// <param name="report">Report whose identity and scope are completed.</param>
        /// <param name="operationTimeUtc">UTC instant assigned to the operation.</param>
        /// <returns>Success, or the error key when the report is not eligible.</returns>
        OperationResult PrepareReport(string sessionToken, PlayerReport report, out DateTime operationTimeUtc);

        /// <summary>
        /// Revokes the account's current session and returns notifications to dispatch outside the lock.
        /// </summary>
        /// <param name="userId">Sanctioned account.</param>
        /// <param name="operationTimeUtc">UTC instant of the sanction.</param>
        /// <returns>Notifications to dispatch outside the lock.</returns>
        IReadOnlyList<Action> RevokeSanctionedSession(int userId, DateTime operationTimeUtc);
    }
}
