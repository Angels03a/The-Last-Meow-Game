namespace TLMG.Client.Models
{
    public class FriendRequestEntry
    {
        public int FriendRequestId { get; set; }

        public string Nickname { get; set; } = string.Empty;

        public string AvatarEmoji { get; set; } = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

        public bool IsIncoming { get; set; }
    }
}