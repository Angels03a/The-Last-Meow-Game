using TLMG.Contracts.DataContracts;

namespace TLMG.Services.Sessions
{
    /// <summary>
    /// Applies votes to the authoritative room and returns notifications for delivery outside the lock.
    /// </summary>
    public interface IKickSessionAccess
    {
        /// <summary>Records an eligible vote and removes the target only after unanimous approval.</summary>
        /// <param name="sessionToken">Current token of the player who votes.</param>
        /// <param name="vote">Room and participant the vote is against.</param>
        /// <returns>Outcome of the vote and, when unanimous, the removal to notify.</returns>
        KickVoteChange RegisterKickVote(string sessionToken, KickVote vote);
    }
}
