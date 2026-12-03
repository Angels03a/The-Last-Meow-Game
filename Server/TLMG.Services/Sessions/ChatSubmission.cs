using System;

namespace TLMG.Services.Sessions
{
    public sealed class ChatSubmission
    {
        public int RoomId { get; set; }

        public Guid ClientMessageId { get; set; }

        public string Text { get; set; }

        public bool IsTextValid { get; set; }

        public string ValidationErrorKey { get; set; }
    }
}