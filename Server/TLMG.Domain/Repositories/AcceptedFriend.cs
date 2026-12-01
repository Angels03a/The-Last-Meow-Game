namespace TLMG.Domain.Repositories
{
    /// <summary>Public identity of an accepted friend returned by the repository.</summary>
    public class AcceptedFriend
    {
        /// <summary>Account identifier used for friendship operations.</summary>
        public int UserId { get; set; }

        /// <summary>Stored display name.</summary>
        public string Nickname { get; set; }

        /// <summary>Stored avatar key, which may be null or a legacy value.</summary>
        public string AvatarKey { get; set; }
    }
}