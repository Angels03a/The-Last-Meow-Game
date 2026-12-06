namespace TLMG.Domain.Repositories
{
    /// <summary>Persists the evidence of completed unanimous expulsions.</summary>
    public interface IKickVotingRepository
    {
        /// <summary>Records all votes atomically; an identical retry must not duplicate votes.</summary>
        /// <param name="voting">Completed vote with its target and voters.</param>
        /// <returns>Outcome of the write.</returns>
        KickVotingWriteStatus RecordCompletedVoting(CompletedKickVoting voting);
    }
}