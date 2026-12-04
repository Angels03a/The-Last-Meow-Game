using System;
using System.Collections.Generic;

namespace TLMG.Services.Sessions
{
    public sealed class LobbyStartSnapshot
    {
        public LobbyStartSnapshot(
            IReadOnlyList<int> readyUserIds,
            long version,
            long countdownId,
            DateTime? countdownEndsAtUtc,
            DateTime serverTimeUtc,
            Guid? matchId,
            DateTime? matchStartedAtUtc,
            int cardsPerPlayerCount)
        {
            ReadyUserIds = readyUserIds;
            Version = version;
            CountdownId = countdownId;
            CountdownEndsAtUtc = countdownEndsAtUtc;
            ServerTimeUtc = serverTimeUtc;
            MatchId = matchId;
            MatchStartedAtUtc = matchStartedAtUtc;
            CardsPerPlayerCount = cardsPerPlayerCount;
        }

        public IReadOnlyList<int> ReadyUserIds { get; }

        public long Version { get; }

        public long CountdownId { get; }

        public DateTime? CountdownEndsAtUtc { get; }

        public DateTime ServerTimeUtc { get; }

        public Guid? MatchId { get; }

        public DateTime? MatchStartedAtUtc { get; }

        public int CardsPerPlayerCount { get; }
    }
}
