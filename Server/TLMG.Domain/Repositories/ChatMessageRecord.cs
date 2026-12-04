using System;

namespace TLMG.Domain.Repositories
{
    public class ChatMessageRecord
    {
        public int UserId { get; set; }

        public ChatMessageScope Scope { get; set; }

        public int? GameId { get; set; }

        public int? RoomNumber { get; set; }

        public string Text { get; set; }

        public DateTime SentAtUtc { get; set; }
    }
}