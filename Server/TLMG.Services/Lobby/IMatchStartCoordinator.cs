using TLMG.Services.Sessions;

namespace TLMG.Services.Lobby
{
    /// <summary>Coordinates durable match starts without adding persistence dependencies to WCF contracts.</summary>
    public interface IMatchStartCoordinator
    {
        /// <summary>Publishes a start only after its identity is committed.</summary>
        /// <param name="caller">Current token and lobby channel of the player.</param>
        /// <param name="roomId">Identifier of the room that starts.</param>
        /// <param name="countdownId">Countdown generation observed by the player.</param>
        /// <returns>Room membership change that carries the outcome.</returns>
        LobbyMembershipChange RequestMatchStart(SessionChannelCaller caller, int roomId, long countdownId);
        /// <summary>Retries cleanup of registrations whose reservations were invalidated.</summary>
        void ReconcileCancelledStarts();
    }
}
