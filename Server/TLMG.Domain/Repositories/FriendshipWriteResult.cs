namespace TLMG.Domain.Repositories
{
    public class FriendshipWriteResult
    {
        public FriendshipWriteStatus Status { get; set; } = FriendshipWriteStatus.DataFailure;

        public int FriendshipId { get; set; }
    }
}
