using System;

namespace TLMG.Domain.Repositories
{
    public sealed class GameParticipantRecord
    {
        public int UserId { get; set; }
        public int? Position { get; set; }
        public int Points { get; set; }
        public GameParticipantFinalStatus FinalStatus { get; set; }
        public DateTime? LeftAtUtc { get; set; }
    }
}
