using System;
using System.Collections.Generic;

namespace TLMG.Domain.Repositories
{
    public sealed class GameFinalization
    {
        public Guid MatchId { get; set; }
        public DateTime EndedAtUtc { get; set; }
        public bool IsAbandoned { get; set; }
        public IReadOnlyList<GameParticipantRecord> Participants { get; set; }
    }
}
