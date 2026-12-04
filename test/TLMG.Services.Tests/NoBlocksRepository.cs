using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal class NoBlocksRepository : IBlockRepository
    {
        internal bool IsLookupFailureEnabled { get; set; }

        public virtual BlockListLookup FindBlocksInvolvingUser(int userId)
        {
            return new BlockListLookup { WasLookupSuccessful = !IsLookupFailureEnabled && userId > 0 };
        }

        public BlockWriteStatus BlockPlayer(int blockerUserId, int blockedUserId)
        {
            return BlockWriteStatus.DataFailure;
        }

        public BlockWriteStatus UnblockPlayer(int blockerUserId, int blockedUserId)
        {
            return BlockWriteStatus.DataFailure;
        }
    }
}
