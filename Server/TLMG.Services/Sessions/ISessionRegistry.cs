using System;
using System.Collections.Generic;

using TLMG.Contracts.DataContracts;

namespace TLMG.Services.Sessions
{
    /// <summary>Manages session lifetime, recovery and connectivity.</summary>
    public interface ISessionRegistry : ISessionLookup
    {
        /// <summary>Starts a registered session and revokes the previous session, if present.</summary>
        /// <param name="newSession">Authenticated player's session.</param>
        /// <param name="sessionToken">New token on success, or null on rejection.</param>
        /// <param name="replacedSession">Previous session notifications, or null when no session was replaced.</param>
        /// <returns>True after registration. A rejection preserves the previous session.</returns>
        bool TryStartRegisteredSession(PlayerSession newSession, out string sessionToken,
            out SessionEnd replacedSession);

        /// <summary>Revokes the token only if the player has no active participation.</summary>
        /// <param name="sessionToken">Current session token.</param>
        /// <param name="sessionEnd">Ended session information, or null if no session ended.</param>
        /// <param name="hasActiveParticipation">Indicates whether active participation prevented logout.</param>
        /// <returns>True only if the session was ended.</returns>
        bool TryLogOut(string sessionToken, out SessionEnd sessionEnd, out bool hasActiveParticipation);

        /// <summary>Evaluates expired connections and prepares notifications for delivery outside the lock.</summary>
        /// <param name="isEvaluationForced">Whether to evaluate regardless of the scheduled sweep interval.</param>
        /// <returns>Deferred notifications, never null.</returns>
        IReadOnlyList<Action> EvaluateConnectionDeadlines(bool isEvaluationForced = true);

        /// <summary>Retrieves the room and match that the current session may recover.</summary>
        /// <param name="sessionToken">Current session token.</param>
        /// <returns>Recovery information or an explicit rejection, with deferred notifications.</returns>
        ResultWithNotification<SessionRecovery> GetRecoveryContext(string sessionToken);

        /// <summary>Processes a channel pulse and prepares an acknowledgement outside the session lock.</summary>
        /// <param name="caller">Session and channel associated with the pulse.</param>
        /// <param name="pulse">Channel type and sequence information.</param>
        /// <param name="echo">Callback for an accepted pulse or invalid session.</param>
        /// <returns>Deferred notifications; stale or repeated pulses need not produce an acknowledgement.</returns>
        IReadOnlyList<Action> ProcessHeartbeat(SessionChannelCaller caller, HeartbeatPulse pulse,
            Action<int, OperationResult> echo);
    }
}