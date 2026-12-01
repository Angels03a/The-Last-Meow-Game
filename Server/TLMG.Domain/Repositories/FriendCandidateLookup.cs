namespace TLMG.Domain.Repositories
{
    /// <summary>Result of resolving an account by its nickname.</summary>
    public class FriendCandidateLookup
    {
        /// <summary>Distinguishes a found account, a missing account and a data failure.</summary>
        public FriendLookupStatus Status { get; set; } = FriendLookupStatus.DataFailure;

        /// <summary>Account identifier; zero when no account was found.</summary>
        public int UserId { get; set; }

        /// <summary>Stored display name; null when no account was found.</summary>
        public string Nickname { get; set; }

        /// <summary>Stored avatar key; null when unavailable.</summary>
        public string AvatarKey { get; set; }
    }
}