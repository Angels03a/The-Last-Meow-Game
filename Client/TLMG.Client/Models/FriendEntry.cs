namespace TLMG.Client.Models
{
    public class FriendEntry
    {
        public int UserId { get; set; }

        public string Nickname { get; set; } = string.Empty;

        public string AvatarEmoji { get; set; } = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

        public bool IsOnline { get; set; }

        public bool CanBeInvited { get; set; }
    }
}