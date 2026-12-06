
using System;

namespace TLMG.Domain.Repositories
{
    /// <summary>Provides persistence for player accounts.</summary>
    public interface IPlayerRepository
    {
        /// <summary>Checks whether an account exists for the supplied email address.</summary>
        /// <param name="email">Lowercase email address to look up.</param>
        /// <returns>
        /// Exists, NotFound, or DataFailure. A failed lookup must remain distinguishable from an absent account.
        /// </returns>
        PlayerExistenceLookupStatus FindEmailExistenceStatus(string email);

        /// <summary>Checks whether an account exists for the supplied nickname.</summary>
        /// <param name="nickname">Nickname to look up.</param>
        /// <returns>
        /// Exists, NotFound, or DataFailure. A failed lookup must remain distinguishable from an absent account.
        /// </returns>
        PlayerExistenceLookupStatus FindNicknameExistenceStatus(string nickname);

        /// <summary>Creates the user and associated player in one transaction.</summary>
        /// <param name="nickname">Account nickname.</param>
        /// <param name="email">Lowercase account email address.</param>
        /// <param name="passwordHash">Password hash.</param>
        /// <returns>
        /// Created when the account is committed, DuplicateAccount when a unique constraint rejects it,
        /// or DataFailure when the write fails or cannot be confirmed.
        /// </returns>
        PlayerCreationStatus CreatePlayer(string nickname, string email, string passwordHash);

        /// <summary>Looks up credentials for the supplied account email address.</summary>
        /// <param name="email">Lowercase email address to look up.</param>
        /// <returns>A non-null lookup result containing credentials and lookup status.</returns>
        PlayerCredentials FindCredentialsByEmail(string email);

        /// <summary>Records the account's last sign-in time.</summary>
        /// <param name="userId">Account identifier.</param>
        /// <param name="lastLogInTimeUtc">UTC sign-in time.</param>
        /// <returns>True when saved and false when the account is missing or the write fails.</returns>
        bool UpdateLastLogInTime(int userId, DateTime lastLogInTimeUtc);

        /// <summary>Returns the highest-scoring active players and optional personal standing.</summary>
        /// <param name="maximumPlayerCount">Maximum number of players to return.</param>
        /// <param name="registeredUserId">Registered user identifier for personal standing, if available.</param>
        /// <returns>Players and query status, always present.</returns>
        LeaderboardLookup FindTopRankedPlayers(
            int maximumPlayerCount,
            int? registeredUserId = null);
    }
}
