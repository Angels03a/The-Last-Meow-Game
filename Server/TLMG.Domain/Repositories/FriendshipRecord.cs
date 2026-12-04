namespace TLMG.Domain.Repositories
{
    public class FriendshipRecord
    {
        public int FriendshipId { get; set; }

        public int SenderUserId { get; set; }

        public int ReceiverUserId { get; set; }

        public string SenderNickname { get; set; }

        public string ReceiverNickname { get; set; }

        public string SenderAvatarKey { get; set; }

        public string ReceiverAvatarKey { get; set; }

        public FriendshipState State { get; set; }
    }
}