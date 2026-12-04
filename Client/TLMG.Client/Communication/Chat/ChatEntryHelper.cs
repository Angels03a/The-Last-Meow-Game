using TLMG.Client.Models;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal static class ChatEntryHelper
    {
        internal static ChatMessageEntry CreateEntry(ChatMessage chatMessage, int localUserId)
        {
            ChatMessageEntry chatMessageEntry = new ChatMessageEntry
            {
                SenderNickname = chatMessage.SenderNickname,
                Text = chatMessage.Text,
                IsLocalSender = chatMessage.SenderUserId == localUserId
            };

            return chatMessageEntry;
        }
    }
}