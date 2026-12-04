using System;
using System.Collections.Generic;

using TLMG.Domain.Engine;

namespace TLMG.Services.Sessions
{
    internal sealed class MatchSnapshot
    {
        internal MatchSnapshot(
            Guid matchId,
            int roomId,
            IReadOnlyList<int> participantUserIds,
            int cardsPerPlayerCount,
            int roundNumber,
            RoundPhase phase,
            int playerInTurnUserId,
            IReadOnlyList<int> guestUserIds = null)
        {
            MatchId = matchId;
            RoomId = roomId;
            ParticipantUserIds = participantUserIds;
            GuestUserIds = guestUserIds ?? Array.Empty<int>();
            CardsPerPlayerCount = cardsPerPlayerCount;
            RoundNumber = roundNumber;
            Phase = phase;
            PlayerInTurnUserId = playerInTurnUserId;
        }

        internal Guid MatchId { get; }

        internal int RoomId { get; }

        internal IReadOnlyList<int> ParticipantUserIds { get; }

        internal IReadOnlyList<int> GuestUserIds { get; }

        internal int CardsPerPlayerCount { get; }

        internal int RoundNumber { get; }

        internal RoundPhase Phase { get; }

        internal int PlayerInTurnUserId { get; }
    }
}
