using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;

namespace TLMG.Services.Sessions
{
    /// <summary>
    /// Coordinates reservations without exposing mutable gameplay state or accessing SQL under the session lock.
    /// </summary>
    public interface IMatchStartRegistry
    {
        /// <summary>Reserves one start attempt or returns the current room state.</summary>
        /// <param name="caller">Current token and lobby channel of the player.</param>
        /// <param name="roomId">Identifier of the room that starts.</param>
        /// <param name="countdownId">Countdown generation observed by the player.</param>
        /// <returns>Reservation to persist, or the current room state when none was made.</returns>
        MatchStartPreparation PrepareMatchStart(SessionChannelCaller caller, int roomId, long countdownId);

        /// <summary>Publishes only a committed and still-valid reservation.</summary>
        /// <param name="caller">Current token and lobby channel of the player.</param>
        /// <param name="preparation">Reservation previously prepared for this start.</param>
        /// <param name="registrationResult">Outcome of persisting the match identity.</param>
        /// <returns>Room membership change that carries the outcome.</returns>
        LobbyMembershipChange CompleteMatchStart(
            SessionChannelCaller caller, MatchStartPreparation preparation, GameRegistrationResult registrationResult);

        /// <summary>Copies cancelled identities for reconciliation outside the session lock.</summary>
        /// <returns>Copy of the identities of cancelled reservations.</returns>
        IReadOnlyList<Guid> FindCancelledMatchIds();

        /// <summary>Removes a cancelled identity once its persistence state has been reconciled.</summary>
        /// <param name="matchId">Identity of the cancelled reservation that was reconciled.</param>
        void ConfirmCancelledMatch(Guid matchId);
    }
}
