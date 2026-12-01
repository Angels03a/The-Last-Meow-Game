namespace TLMG.Domain.Repositories
{
    /// <summary>A pending request viewed from the requesting account.</summary>
    public class PendingFriendRequest
    {
        /// <summary>Identifier used to answer the request.</summary>
        public int FriendshipId { get; set; }

        /// <summary>Account identifier of the other participant.</summary>
        public int OtherUserId { get; set; }

        /// <summary>Stored display name of the other participant.</summary>
        public string OtherNickname { get; set; }

        /// <summary>Stored avatar key of the other participant, possibly unavailable.</summary>
        public string OtherAvatarKey { get; set; }

        /// <summary>True when the requesting account received the request.</summary>
        public bool IsIncoming { get; set; }
    }
}