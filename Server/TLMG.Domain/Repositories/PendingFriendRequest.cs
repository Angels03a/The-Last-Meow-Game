namespace TLMG.Domain.Repositories
{
    public class PendingFriendRequest
    {
        public int FriendshipId { get; set; }

        public int OtherUserId { get; set; }

        public string OtherNickname { get; set; }

        public string OtherAvatarKey { get; set; }

        public bool IsIncoming { get; set; }
    }
}