using System;
using System.Collections.Generic;

using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    public sealed class ChatReservation
    {
        public ChatReservation(DateTime sentAtUtc, IReadOnlyList<IChatManagerCallback> recipients)
        {
            SentAtUtc = sentAtUtc;
            Recipients = recipients;
        }

        public DateTime SentAtUtc { get; }

        public IReadOnlyList<IChatManagerCallback> Recipients { get; }
    }
}