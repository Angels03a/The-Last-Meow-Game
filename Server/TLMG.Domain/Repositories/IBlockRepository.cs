namespace TLMG.Domain.Repositories
{
    /// <summary>
    /// Provides persistent directional blocks without changing existing friendships.
    /// </summary>
    public interface IBlockRepository
    {
        /// <summary>
        /// Prevents future restricted interactions from the blocked account.
        /// Repeated blocks do not create additional records.
        /// </summary>
        /// <param name="blockerUserId">Account that owns the block.</param>
        /// <param name="blockedUserId">Account being blocked.</param>
        /// <returns>Outcome of the write, or a data failure.</returns>
        BlockWriteStatus BlockPlayer(int blockerUserId, int blockedUserId);

        /// <summary>
        /// Removes only the block owned by the specified account.
        /// A block in the opposite direction remains effective.
        /// </summary>
        /// <param name="blockerUserId">Account that owns the block.</param>
        /// <param name="blockedUserId">Account whose block is removed.</param>
        /// <returns>Outcome of the write, or a data failure.</returns>
        BlockWriteStatus UnblockPlayer(int blockerUserId, int blockedUserId);

        /// <summary>
        /// Retrieves blocks in both directions so room admission and directional restrictions
        /// can be evaluated. A failed lookup must not be treated as an empty block list.
        /// </summary>
        /// <param name="userId">Account whose blocks are retrieved in both directions.</param>
        /// <returns>A non-null lookup; check its success flag before using the list.</returns>
        BlockListLookup FindBlocksInvolvingUser(int userId);
    }
}
