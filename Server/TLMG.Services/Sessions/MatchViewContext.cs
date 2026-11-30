using System;
using System.Collections.Generic;

using TLMG.Domain.Engine;

namespace TLMG.Services.Sessions
{
    internal sealed class MatchViewContext
    {
        internal MatchViewContext(
            Guid matchId,
            int version,
            MatchState matchState,
            IReadOnlyDictionary<int, string> nicknamesByUserId,
            IReadOnlyDictionary<int, string> avatarKeysByUserId,
            MatchChallengeRecord lastChallenge,
            IReadOnlyList<int> guestUserIds = null)
        {
            MatchId = matchId;
            Version = version;
            MatchState = matchState;
            NicknamesByUserId = nicknamesByUserId;
            AvatarKeysByUserId = avatarKeysByUserId;
            LastChallenge = lastChallenge;
            GuestUserIds = guestUserIds;
        }

        internal Guid MatchId { get; }

        internal int Version { get; }

        internal MatchState MatchState { get; }

        internal IReadOnlyDictionary<int, string> NicknamesByUserId { get; }

        internal IReadOnlyDictionary<int, string> AvatarKeysByUserId { get; }

        internal IReadOnlyList<int> GuestUserIds { get; }

        internal MatchChallengeRecord LastChallenge { get; }
    }
}