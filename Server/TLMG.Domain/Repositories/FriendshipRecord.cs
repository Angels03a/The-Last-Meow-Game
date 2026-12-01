namespace TLMG.Domain.Repositories
{
    /// <summary>Stored friendship and public identities of its two participants.</summary>
    public class FriendshipRecord
    {
        /// <summary>Identifier used to answer or reopen the request.</summary>
        public int FriendshipId { get; set; }

        /// <summary>Account that sent the request.</summary>
        public int SenderUserId { get; set; }

        /// <summary>Account that received the request.</summary>
        public int ReceiverUserId { get; set; }

        /// <summary>Stored display name of the sender.</summary>
        public string SenderNickname { get; set; }

        /// <summary>Stored display name of the receiver.</summary>
        public string ReceiverNickname { get; set; }

        /// <summary>Stored avatar key of the sender, possibly unavailable.</summary>
        public string SenderAvatarKey { get; set; }

        /// <summary>Stored avatar key of the receiver, possibly unavailable.</summary>
        public string ReceiverAvatarKey { get; set; }

        /// <summary>Current persisted state.</summary>
        public FriendshipState State { get; set; }
    }
}