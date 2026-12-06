using System;

namespace TLMG.Domain.Repositories
{
    /// <summary>Persists match identities and reconciles unpublished or interrupted matches.</summary>
    public interface IGameHistoryRepository
    {
        /// <summary>Registers the same authorized match at most once.</summary>
        /// <param name="registration">Identity, mode and participants of the authorized match.</param>
        /// <returns>Registration outcome for the match identity.</returns>
        GameRegistrationResult RegisterStartedMatch(GameRegistration registration);

        /// <summary>Commits the final result and registered player statistics together.</summary>
        /// <param name="gameFinalization">Final result and statistics of the registered participants.</param>
        /// <returns>Outcome of the finalization.</returns>
        GameFinalizationStatus FinalizeMatch(GameFinalization gameFinalization);

        /// <summary>Closes a cancelled reservation without awarding historical points.</summary>
        /// <param name="matchId">Identity of the cancelled reservation.</param>
        /// <returns>True when the reservation is closed; false on a data failure.</returns>
        bool AbandonUnpublishedMatch(Guid matchId);

        /// <summary>Closes interrupted matches before the sole authoritative server accepts new starts.</summary>
        /// <returns>True when interrupted matches were closed; false on a data failure.</returns>
        bool RecoverInterruptedMatches();
    }
}
