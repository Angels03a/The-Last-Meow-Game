using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal sealed class PlayerRepositoryStub : IPlayerRepository
    {
        internal PlayerExistenceLookupStatus EmailStatus { get; set; }

        internal PlayerExistenceLookupStatus NicknameStatus { get; set; }

        internal PlayerCreationStatus CreationStatus { get; set; } = PlayerCreationStatus.Created;

        internal PlayerExistenceLookupStatus? EmailStatusAfterCreation { get; set; }

        internal PlayerExistenceLookupStatus? NicknameStatusAfterCreation { get; set; }

        internal bool IsUpdateSuccessful { get; set; } = true;

        internal bool IsLookupExceptionEnabled { get; set; }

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

            if (IsLookupExceptionEnabled)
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

        public PlayerCreationStatus CreatePlayer(string nickname, string email, string passwordHash)
        {
            CreatedPlayers.Add(new CreatedPlayerRecord(nickname, email, passwordHash));
            if (EmailStatusAfterCreation.HasValue)
            {
                EmailStatus = EmailStatusAfterCreation.Value;
            }
            if (NicknameStatusAfterCreation.HasValue)
            {
                NicknameStatus = NicknameStatusAfterCreation.Value;
            }

            return CreationStatus;
        }

        public PlayerCredentials FindCredentialsByEmail(string email)
        {
            LookedUpEmails.Add(email);

            if (IsLookupExceptionEnabled)
            {
                throw new InvalidOperationException("Fallo sintético del repositorio.");
            }

            return Credentials;
        }

        public bool UpdateLastLogInTime(int userId, DateTime lastLogInTimeUtc)
        {
            UpdatedLogInUserIds.Add(userId);

            return IsUpdateSuccessful;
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