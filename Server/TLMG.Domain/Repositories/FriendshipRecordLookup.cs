namespace TLMG.Domain.Repositories
{
    public class FriendshipRecordLookup
    {
        public FriendLookupStatus Status { get; set; } = FriendLookupStatus.DataFailure;

        public FriendshipRecord Record { get; set; }
    }
}
