using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Linq;

using log4net;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.DataAccess.Repositories
{
    public class PlayerRepository : IPlayerRepository
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PlayerRepository));

        public PlayerExistenceLookupStatus FindEmailExistenceStatus(string email)
        {
            PlayerExistenceLookupStatus playerExistenceLookupStatus;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    bool hasMatchingPlayer =
                        (from user in context.User where user.email == email select user.id_user).Any();
                    playerExistenceLookupStatus = ConvertToExistenceStatus(hasMatchingPlayer);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Falló la conexión al consultar la disponibilidad del correo.", sqlException);
                playerExistenceLookupStatus = PlayerExistenceLookupStatus.DataFailure;
            }
            catch (DataException dataException)
            {
                _log.Error("Falló la consulta de disponibilidad del correo.", dataException);
                playerExistenceLookupStatus = PlayerExistenceLookupStatus.DataFailure;
            }

            return playerExistenceLookupStatus;
        }

        public PlayerExistenceLookupStatus FindNicknameExistenceStatus(string nickname)
        {
            PlayerExistenceLookupStatus playerExistenceLookupStatus;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    bool hasMatchingPlayer = (from user in context.User
                                         where user.nickname == nickname
                                         select user.id_user).Any();
                    playerExistenceLookupStatus = ConvertToExistenceStatus(hasMatchingPlayer);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Falló la conexión al consultar la disponibilidad del apodo.", sqlException);
                playerExistenceLookupStatus = PlayerExistenceLookupStatus.DataFailure;
            }
            catch (DataException dataException)
            {
                _log.Error("Falló la consulta de disponibilidad del apodo.", dataException);
                playerExistenceLookupStatus = PlayerExistenceLookupStatus.DataFailure;
            }

            return playerExistenceLookupStatus;
        }

        public PlayerCreationStatus CreatePlayer(string nickname, string email, string passwordHash)
        {
            PlayerCreationStatus creationStatus = PlayerCreationStatus.DataFailure;
            User newUser = new User
            {
                email = email,
                nickname = nickname,
                password_hash = passwordHash,
                state = ValidationRules.ActiveUserState,
                profile_image = ValidationRules.DefaultProfileImage,
                last_time = DateTime.UtcNow
            };

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                using (DbContextTransaction insertPlayerTransaction = context.Database.BeginTransaction())
                {
                    InsertPlayerWithInitialStatistics(context, newUser);
                    insertPlayerTransaction.Commit();
                    creationStatus = PlayerCreationStatus.Created;
                }
            }
            catch (SqlException sqlException)
            {
                creationStatus = ResolveCreationFailure(sqlException, creationStatus);
            }
            catch (DataException dataException)
            {
                creationStatus = ResolveCreationFailure(dataException, creationStatus);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                creationStatus = ResolveCreationFailure(invalidOperationException, creationStatus);
            }

            return creationStatus;
        }

        public PlayerCredentials FindCredentialsByEmail(string email)
        {
            PlayerCredentials playerCredentials;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    playerCredentials = (from user in context.User.AsNoTracking()
                                         where user.email == email
                                         select new PlayerCredentials
                                         {
                                             Status = CredentialsLookupStatus.Found,
                                             UserId = user.id_user,
                                             Nickname = user.nickname,
                                             AvatarKey = user.profile_image,
                                             PasswordHash = user.password_hash,
                                             State = user.state
                                         })
                        .FirstOrDefault();
                }

                if (playerCredentials == null)
                {
                    playerCredentials = new PlayerCredentials { Status = CredentialsLookupStatus.NotFound };
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Falló la conexión al leer las credenciales.", sqlException);
                playerCredentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };
            }
            catch (DataException dataException)
            {
                _log.Error(
                    "Falló la lectura de las credenciales.",
                    dataException);
                playerCredentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error("Entity Framework no pudo leer las credenciales.", invalidOperationException);
                playerCredentials = new PlayerCredentials { Status = CredentialsLookupStatus.DataFailure };
            }

            return playerCredentials;
        }

        public bool UpdateLastLogInTime(int userId, DateTime lastLogInTimeUtc)
        {
            bool wasLastLogInTimeUpdated = false;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    User existingUser = (from user in context.User
                                         where user.id_user == userId
                                         select user).FirstOrDefault();

                    if (existingUser != null)
                    {
                        existingUser.last_time = lastLogInTimeUtc;
                        context.SaveChanges();
                        wasLastLogInTimeUpdated = true;
                    }
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(
                    string.Format("Falló la conexión al actualizar la hora de acceso del jugador {0}.", userId),
                    sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error(
                    string.Format("Falló la actualización de la hora de acceso del jugador {0}.", userId),
                    dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo actualizar la hora de acceso del jugador {0}; "
                        + "la escritura no está confirmada.",
                        userId),
                    invalidOperationException);
            }

            return wasLastLogInTimeUpdated;
        }

        public LeaderboardLookup FindTopRankedPlayers(int maximumPlayerCount, int? registeredUserId = null)
        {
            LeaderboardLookup leaderboardLookup = new LeaderboardLookup
            {
                Players = new List<RankedPlayer>()
            };

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                using (DbContextTransaction transaction =
                    context.Database.BeginTransaction(IsolationLevel.Serializable))
                {
                    IQueryable<RankedPlayer> rankedPlayersQuery =
                        from player in context.Player.AsNoTracking()
                        join user in context.User.AsNoTracking() on player.id_user equals user.id_user
                        where user.state == ValidationRules.ActiveUserState
                        orderby player.total_points descending, player.points_reached_at_utc, player.id_player
                        select new RankedPlayer
                        {
                            Nickname = user.nickname,
                            ProfileImage = user.profile_image,
                            TotalPoints = player.total_points,
                            TotalWins = player.total_wins,
                            TotalGamesPlayed = player.total_games_played
                        };

                    LeaderboardLookup successfulLookup = new LeaderboardLookup
                    {
                        Players = rankedPlayersQuery.Take(maximumPlayerCount).ToList()
                    };

                    if (registeredUserId.HasValue)
                    {
                        PopulatePersonalStanding(context, successfulLookup, registeredUserId.Value);
                    }

                    transaction.Commit();
                    successfulLookup.WasLeaderboardLookupSuccessful = true;
                    leaderboardLookup = successfulLookup;
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Falló la consulta de clasificación en la base de datos.", sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error("No se pudieron leer los datos de clasificación.", dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error("Entity Framework no pudo leer la clasificación.", invalidOperationException);
            }

            return leaderboardLookup;
        }

        private static void PopulatePersonalStanding(
            TLMG_DBEntities context, LeaderboardLookup leaderboardLookup, int registeredUserId)
        {
            IQueryable<Player> activePlayers = PlayerRankingQuery.FindActivePlayers(context);
            Player currentPlayer = (from player in activePlayers
                                    where player.id_user == registeredUserId
                                    select player).FirstOrDefault();

            if (currentPlayer != null)
            {
                leaderboardLookup.PersonalRank = PlayerRankingQuery.FindRank(activePlayers, currentPlayer);
                leaderboardLookup.PersonalPoints = currentPlayer.total_points;
            }
        }

        private static PlayerCreationStatus ResolveCreationFailure(Exception creationFailure,
            PlayerCreationStatus confirmedStatus)
        {
            PlayerCreationStatus creationStatus = PlayerCreationStatus.DataFailure;

            if (confirmedStatus == PlayerCreationStatus.Created)
            {
                _log.Error("La cuenta se confirmó, pero falló la liberación del contexto de datos.", creationFailure);
                creationStatus = confirmedStatus;
            }
            else if (SqlErrorInspector.TryFindUniquenessErrorNumber(creationFailure, out int errorNumber))
            {
                _log.WarnFormat("Una restricción de unicidad rechazó el registro de la cuenta: {0}",
                    SqlErrorInspector.DescribeUniquenessViolation(creationFailure, errorNumber));
                creationStatus = PlayerCreationStatus.DuplicateAccount;
            }
            else
            {
                _log.Error("Falló el registro de la cuenta.", creationFailure);
            }

            return creationStatus;
        }

        private static PlayerExistenceLookupStatus ConvertToExistenceStatus(bool hasMatchingPlayer)
        {
            PlayerExistenceLookupStatus playerExistenceLookupStatus = PlayerExistenceLookupStatus.NotFound;

            if (hasMatchingPlayer)
            {
                playerExistenceLookupStatus = PlayerExistenceLookupStatus.Exists;
            }

            return playerExistenceLookupStatus;
        }

        private static void InsertPlayerWithInitialStatistics(TLMG_DBEntities context, User newUser)
        {
            context.User.Add(newUser);
            context.SaveChanges();

            Player newPlayer = new Player
            {
                id_user = newUser.id_user,
                total_points = ValidationRules.InitialStatisticValue,
                total_wins = ValidationRules.InitialStatisticValue,
                total_games_played = ValidationRules.InitialStatisticValue,
                points_reached_at_utc = DateTime.UtcNow
            };

            context.Player.Add(newPlayer);
            context.SaveChanges();
        }
    }
}