namespace TLMG.Domain.Repositories
{
    public class FriendCandidateLookup
    {
        public FriendLookupStatus Status { get; set; } = FriendLookupStatus.DataFailure;

        public int UserId { get; set; }

        public string Nickname { get; set; }

        public string AvatarKey { get; set; }
    }
}