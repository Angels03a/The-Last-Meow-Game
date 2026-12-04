namespace TLMG.Client.Models
{
    public class ChatMessageEntry
    {
        public string SenderNickname { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;

        public bool IsLocalSender { get; set; }
    }
}