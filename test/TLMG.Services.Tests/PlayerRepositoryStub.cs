using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal sealed class PlayerRepositoryStub : IPlayerRepository
    {
        internal PlayerExistenceLookupStatus EmailStatus { get; set; }

        internal PlayerExistenceLookupStatus NicknameStatus { get; set; }

        internal bool SaveSucceeds { get; set; } = true;

        internal bool UpdateSucceeds { get; set; } = true;

        internal bool ThrowOnLookup { get; set; }

        internal PlayerCredentials Credentials { get; set; } = new PlayerCredentials();

        internal LeaderboardLookup Leaderboard { get; set; } = new LeaderboardLookup();

        internal List<int> RequestedLeaderboardLimits { get; } = new List<int>();

        internal List<int?> RequestedLeaderboardUserIds { get; } = new List<int?>();

        internal List<string> LookedUpEmails { get; } = new List<string>();

        internal List<string> LookedUpNicknames { get; } = new List<string>();

        internal List<CreatedPlayerRecord> CreatedPlayers { get; } = new List<CreatedPlayerRecord>();

        internal List<int> UpdatedLogInUserIds { get; } = new List<int>();

        public PlayerExistenceLookupStatus FindEmailExistenceStatus(string email)
        {
            LookedUpEmails.Add(email);

            if (ThrowOnLookup)
            {
                throw new InvalidOperationException("Fallo sintético del repositorio.");
            }

            return EmailStatus;
        }

        public PlayerExistenceLookupStatus FindNicknameExistenceStatus(string nickname)
        {
            LookedUpNicknames.Add(nickname);

            return NicknameStatus;
        }

        public bool CreatePlayer(string nickname, string email, string passwordHash)
        {
            CreatedPlayers.Add(new CreatedPlayerRecord(nickname, email, passwordHash));

            return SaveSucceeds;
        }

        public PlayerCredentials FindCredentialsByEmail(string email)
        {
            LookedUpEmails.Add(email);

            if (ThrowOnLookup)
            {
                throw new InvalidOperationException("Fallo sintético del repositorio.");
            }

            return Credentials;
        }

        public bool UpdateLastLogInTime(int userId, DateTime lastLogInTimeUtc)
        {
            UpdatedLogInUserIds.Add(userId);

            return UpdateSucceeds;
        }

        public LeaderboardLookup FindTopRankedPlayers(
            int maximumPlayerCount,
            int? registeredUserId = null)
        {
            RequestedLeaderboardLimits.Add(maximumPlayerCount);
            RequestedLeaderboardUserIds.Add(registeredUserId);

            return Leaderboard;
        }

        internal sealed class CreatedPlayerRecord
        {
            internal CreatedPlayerRecord(string nickname, string email, string passwordHash)
            {
                Nickname = nickname;
                Email = email;
                PasswordHash = passwordHash;
            }

            internal string Nickname { get; }

            internal string Email { get; }

            internal string PasswordHash { get; }
        }
    }
}