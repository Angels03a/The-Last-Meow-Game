using System;
using System.Collections.Generic;

using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    public sealed class ChatDelivery
    {
        public ChatDelivery(ChatSubmission submission, PlayerSession sender, ChatReservation reservation)
        {
            RoomId = submission.RoomId;
            ClientMessageId = submission.ClientMessageId;
            Sender = sender;
            Text = submission.Text;
            SentAtUtc = reservation.SentAtUtc;
            Recipients = reservation.Recipients;
        }

        public int RoomId { get; }

        public Guid ClientMessageId { get; }

        public PlayerSession Sender { get; }

        public string Text { get; }

        public DateTime SentAtUtc { get; }

        public IReadOnlyList<IChatManagerCallback> Recipients { get; }
    }
}