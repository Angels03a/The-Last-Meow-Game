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
    public sealed class GameHistoryRepository : IGameHistoryRepository
    {
        private const int NoGameId = 0;
        private const int MinimumRegisteredUserId = 1;
        private const int FirstPosition = 1;
        private const string InProgressGameState = "GAME_IN_PROGRESS";
        private const string AbandonedGameState = "GAME_ABANDONED";
        private const string FinishedGameState = "GAME_FINISHED";
        private const string RegistrationFailureFormat =
            "Falló el registro de la partida {0}; resultado devuelto: {1}.";
        private const string CancellationFailureFormat =
            "Falló la cancelación de la partida {0}; resultado devuelto: {1}.";
        private const string RecoveryFailureFormat =
            "Falló la reconciliación de partidas interrumpidas; resultado devuelto: {0}.";
        private const string FinalizationFailureFormat =
            "Falló la finalización de la partida {0}; resultado devuelto: {1}.";

        private static readonly ILog _log = LogManager.GetLogger(typeof(GameHistoryRepository));

        public GameRegistrationResult RegisterStartedMatch(GameRegistration gameRegistration)
        {
            GameRegistrationResult gameRegistrationResult = new GameRegistrationResult
            {
                GameRegistrationStatus = GameRegistrationStatus.DataFailure,
                GameId = NoGameId
            };

            string gameModeText;

            if (IsValidRegistration(gameRegistration)
                && TryConvertToModeText(gameRegistration.CardsPerPlayerCount, out gameModeText))
            {
                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    using (DbContextTransaction transaction =
                        context.Database.BeginTransaction(IsolationLevel.Serializable))
                    {
                        GameRegistrationResult resolvedRegistration =
                            ResolveRegistration(context, gameRegistration, gameModeText);

                        if (IsConfirmableRegistration(resolvedRegistration.GameRegistrationStatus))
                        {
                            transaction.Commit();
                        }

                        gameRegistrationResult = resolvedRegistration;
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error(string.Format(RegistrationFailureFormat, gameRegistration.MatchId,
                        gameRegistrationResult.GameRegistrationStatus), sqlException);
                }
                catch (DataException dataException)
                {
                    _log.Error(string.Format(RegistrationFailureFormat, gameRegistration.MatchId,
                        gameRegistrationResult.GameRegistrationStatus), dataException);
                }
                catch (InvalidOperationException invalidOperationException)
                {
                    _log.Error(string.Format(RegistrationFailureFormat, gameRegistration.MatchId,
                        gameRegistrationResult.GameRegistrationStatus), invalidOperationException);
                }
            }
            else
            {
                gameRegistrationResult.GameRegistrationStatus = GameRegistrationStatus.InvalidRegistration;
            }

            return gameRegistrationResult;
        }

        public bool AbandonUnpublishedMatch(Guid matchId)
        {
            bool wasMatchCancellationReconciled = false;

            if (matchId != Guid.Empty)
            {
                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    using (DbContextTransaction transaction =
                        context.Database.BeginTransaction(IsolationLevel.Serializable))
                    {
                        Game existingGame = (from game in context.Game.Include(nameof(Game.Game_Player))
                                             where game.match_id == matchId
                                             select game).FirstOrDefault();

                        if (existingGame == null || existingGame.state == AbandonedGameState)
                        {
                            transaction.Commit();
                            wasMatchCancellationReconciled = true;
                        }
                        else if (existingGame.state == InProgressGameState)
                        {
                            CloseGameWithoutPoints(existingGame, DateTime.UtcNow);
                            context.SaveChanges();
                            transaction.Commit();
                            wasMatchCancellationReconciled = true;
                        }
                        else
                        {
                            _log.WarnFormat("No se puede abandonar la partida {0} en el estado {1}.",
                                matchId, existingGame.state);
                        }
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error(string.Format(CancellationFailureFormat, matchId, wasMatchCancellationReconciled),
                        sqlException);
                }
                catch (DataException dataException)
                {
                    _log.Error(string.Format(CancellationFailureFormat, matchId, wasMatchCancellationReconciled),
                        dataException);
                }
                catch (InvalidOperationException invalidOperationException)
                {
                    _log.Error(string.Format(CancellationFailureFormat, matchId, wasMatchCancellationReconciled),
                        invalidOperationException);
                }
            }

            return wasMatchCancellationReconciled;
        }

        public bool RecoverInterruptedMatches()
        {
            bool wasRecoverySuccessful = false;

            try
            {
                List<Guid> reconciledMatchIds = new List<Guid>();

                using (TLMG_DBEntities context = new TLMG_DBEntities())
                using (DbContextTransaction transaction =
                    context.Database.BeginTransaction(IsolationLevel.Serializable))
                {
                    List<Game> interruptedGames =
                        (from game in context.Game.Include(nameof(Game.Game_Player))
                         where game.match_id.HasValue
                             && game.state == InProgressGameState
                         select game).ToList();

                    DateTime recoveryTimeUtc = DateTime.UtcNow;

                    foreach (Game interruptedGame in interruptedGames)
                    {
                        CloseGameWithoutPoints(interruptedGame, recoveryTimeUtc);
                        reconciledMatchIds.Add(interruptedGame.match_id.Value);
                    }

                    context.SaveChanges();
                    transaction.Commit();

                    wasRecoverySuccessful = true;
                }

                foreach (Guid matchId in reconciledMatchIds)
                {
                    _log.WarnFormat(
                        "Se reconcilió la partida interrumpida {0}. " +
                        "La partida permanecía en curso al iniciar el servidor " +
                        "y se cerró por abandono sin otorgar puntos.",
                        matchId);
                }

                _log.InfoFormat(
                    "Reconciliación de partidas interrumpidas confirmada. " +
                    "Total de partidas cerradas: {0}.",
                    reconciledMatchIds.Count);
            }
            catch (SqlException sqlException)
            {
                _log.Error(
                    string.Format(RecoveryFailureFormat, wasRecoverySuccessful),
                    sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error(
                    string.Format(RecoveryFailureFormat, wasRecoverySuccessful),
                    dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format(RecoveryFailureFormat, wasRecoverySuccessful),
                    invalidOperationException);
            }

            return wasRecoverySuccessful;
        }

        public GameFinalizationStatus FinalizeMatch(GameFinalization gameFinalization)
        {
            GameFinalizationStatus finalizationStatus = GameFinalizationStatus.InvalidFinalization;

            if (IsValidFinalization(gameFinalization))
            {
                finalizationStatus = GameFinalizationStatus.DataFailure;

                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    using (DbContextTransaction transaction =
                        context.Database.BeginTransaction(IsolationLevel.Serializable))
                    {
                        Guid matchId = gameFinalization.MatchId;
                        Game existingGame = (from game in context.Game
                                             where game.match_id == matchId
                                             select game).FirstOrDefault();

                        if (existingGame == null)
                        {
                            finalizationStatus = GameFinalizationStatus.FinalizationConflict;
                        }
                        else
                        {
                            List<Game_Player> registeredParticipants =
                                (from participant in context.Game_Player.Include(nameof(Game_Player.Player))
                                 where participant.id_game == existingGame.id_game && participant.id_player.HasValue
                                 select participant).ToList();

                            GameFinalizationStatus transactionStatus = ApplyMatchFinalization(
                                existingGame, registeredParticipants, gameFinalization);

                            if (transactionStatus == GameFinalizationStatus.Saved)
                            {
                                context.SaveChanges();
                            }

                            if (transactionStatus == GameFinalizationStatus.Saved
                                || transactionStatus == GameFinalizationStatus.AlreadySaved)
                            {
                                transaction.Commit();
                            }

                            finalizationStatus = transactionStatus;
                        }
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error(string.Format(FinalizationFailureFormat, gameFinalization.MatchId,
                        finalizationStatus), sqlException);
                }
                catch (DataException dataException)
                {
                    _log.Error(string.Format(FinalizationFailureFormat, gameFinalization.MatchId,
                        finalizationStatus), dataException);
                }
                catch (InvalidOperationException invalidOperationException)
                {
                    _log.Error(string.Format(FinalizationFailureFormat, gameFinalization.MatchId,
                        finalizationStatus), invalidOperationException);
                }
            }

            return finalizationStatus;
        }

        private static GameFinalizationStatus ApplyMatchFinalization(Game game,
            List<Game_Player> registeredParticipants, GameFinalization gameFinalization)
        {
            GameFinalizationStatus finalizationStatus = GameFinalizationStatus.FinalizationConflict;
            Dictionary<int, GameParticipantRecord> participantRecordsByUserId =
                new Dictionary<int, GameParticipantRecord>();

            foreach (GameParticipantRecord participantRecord in gameFinalization.Participants)
            {
                participantRecordsByUserId.Add(participantRecord.UserId, participantRecord);
            }
            DateTime endedAtUtc = TruncateToDatabasePrecision(gameFinalization.EndedAtUtc);
            string finalGameState = FinishedGameState;

            if (gameFinalization.IsAbandoned)
            {
                finalGameState = AbandonedGameState;
            }

            bool hasMatchingParticipants = HasMatchingFinalizationParticipants(
                registeredParticipants, participantRecordsByUserId, endedAtUtc);
            bool hasValidGameDates = game.game_start_date.HasValue && game.game_start_date.Value <= endedAtUtc;

            if (hasMatchingParticipants && hasValidGameDates)
            {
                bool hasSavedGame = game.state == finalGameState && game.game_ending_date == endedAtUtc;
                if (hasSavedGame && HasSavedParticipantRecords(registeredParticipants, participantRecordsByUserId))
                {
                    finalizationStatus = GameFinalizationStatus.AlreadySaved;
                }
                else if (CanFinalizeGame(game, registeredParticipants))
                {
                    SaveParticipantRecords(
                        registeredParticipants, participantRecordsByUserId, gameFinalization.IsAbandoned);
                    game.state = finalGameState;
                    game.game_ending_date = endedAtUtc;
                    finalizationStatus = GameFinalizationStatus.Saved;
                }
            }

            return finalizationStatus;
        }

        private static bool CanFinalizeGame(Game game, List<Game_Player> registeredParticipants)
        {
            bool isOpenGame = game.state == InProgressGameState && !game.game_ending_date.HasValue;
            bool canFinalizeGame = isOpenGame && registeredParticipants.All(HasInitialParticipantState);

            return canFinalizeGame;
        }

        private static bool HasMatchingFinalizationParticipants(List<Game_Player> registeredParticipants,
            Dictionary<int, GameParticipantRecord> participantRecordsByUserId, DateTime endedAtUtc)
        {
            bool hasMatchingParticipants = registeredParticipants.Count == participantRecordsByUserId.Count;
            HashSet<int> matchedUserIds = new HashSet<int>();

            for (int participantIndex = 0;
                hasMatchingParticipants && participantIndex < registeredParticipants.Count;
                participantIndex++)
            {
                Game_Player participant = registeredParticipants[participantIndex];
                GameParticipantRecord participantRecord;
                bool isNewParticipant = participant.Player != null && matchedUserIds.Add(participant.Player.id_user);
                hasMatchingParticipants = isNewParticipant
                    && participantRecordsByUserId.TryGetValue(participant.Player.id_user, out participantRecord)
                    && HasValidParticipantDates(participant, participantRecord, endedAtUtc);
            }

            return hasMatchingParticipants;
        }

        private static bool HasValidParticipantDates(Game_Player participant,
            GameParticipantRecord participantRecord, DateTime endedAtUtc)
        {
            DateTime? leftAtUtc = NormalizeExitDate(participantRecord.LeftAtUtc);
            bool hasValidDates = participant.joined_at <= endedAtUtc && IsExitAfterJoin(participant, leftAtUtc);

            return hasValidDates;
        }

        private static bool HasInitialParticipantState(Game_Player participant)
        {
            bool hasInitialState = HasNoResult(participant) && HasInitialPointsWithoutExit(participant);

            return hasInitialState;
        }

        private static bool HasSavedParticipantRecords(List<Game_Player> registeredParticipants,
            Dictionary<int, GameParticipantRecord> participantRecordsByUserId)
        {
            bool hasSavedRecords = true;

            for (int participantIndex = 0;
                hasSavedRecords && participantIndex < registeredParticipants.Count;
                participantIndex++)
            {
                Game_Player participant = registeredParticipants[participantIndex];
                GameParticipantRecord participantRecord = participantRecordsByUserId[participant.Player.id_user];
                hasSavedRecords = HasSavedResult(participant, participantRecord)
                    && HasSavedExit(participant, participantRecord);
            }

            return hasSavedRecords;
        }

        private static void SaveParticipantRecords(List<Game_Player> registeredParticipants,
            Dictionary<int, GameParticipantRecord> participantRecordsByUserId, bool isAbandoned)
        {
            DateTime pointsReachedAtUtc = DateTime.UtcNow;

            foreach (Game_Player participant in registeredParticipants)
            {
                GameParticipantRecord participantRecord = participantRecordsByUserId[participant.Player.id_user];
                participant.final_position = participantRecord.Position;
                participant.points_earned = participantRecord.Points;
                participant.outcome = ConvertFinalStatusToDatabaseValue(participantRecord.FinalStatus);
                participant.left_at = NormalizeExitDate(participantRecord.LeftAtUtc);

                if (!isAbandoned)
                {
                    UpdatePlayerStatistics(participant.Player, participantRecord, pointsReachedAtUtc);
                }
            }
        }

        private static void UpdatePlayerStatistics(Player player, GameParticipantRecord participantRecord,
            DateTime pointsReachedAtUtc)
        {
            const int StatisticIncrement = 1;
            player.total_points += participantRecord.Points;
            player.total_games_played += StatisticIncrement;

            if (participantRecord.Points > ValidationRules.InitialStatisticValue)
            {
                player.points_reached_at_utc = pointsReachedAtUtc;
            }

            if (participantRecord.FinalStatus == GameParticipantFinalStatus.Winner)
            {
                player.total_wins += StatisticIncrement;
            }
        }

        private static DateTime? NormalizeExitDate(DateTime? leftAtUtc)
        {
            DateTime? normalizedDate = null;

            if (leftAtUtc.HasValue)
            {
                normalizedDate = TruncateToDatabasePrecision(leftAtUtc.Value);
            }

            return normalizedDate;
        }

        private static bool IsValidFinalization(GameFinalization gameFinalization)
        {
            bool isValidFinalization = gameFinalization != null && HasValidFinalizationContent(gameFinalization);

            if (isValidFinalization)
            {
                isValidFinalization = HasValidParticipantRecords(gameFinalization);
            }

            return isValidFinalization;
        }

        private static bool HasValidParticipantRecords(GameFinalization gameFinalization)
        {
            bool hasValidRecords = true;
            HashSet<int> registeredUserIds = new HashSet<int>();
            HashSet<int> finalPositions = new HashSet<int>();

            IReadOnlyList<GameParticipantRecord> participantRecords = gameFinalization.Participants;

            for (int recordIndex = 0; hasValidRecords && recordIndex < participantRecords.Count; recordIndex++)
            {
                GameParticipantRecord participantRecord = participantRecords[recordIndex];
                hasValidRecords = IsValidParticipantRecord(participantRecord, gameFinalization)
                    && registeredUserIds.Add(participantRecord.UserId);

                if (hasValidRecords && participantRecord.Position.HasValue)
                {
                    hasValidRecords = finalPositions.Add(participantRecord.Position.Value);
                }
            }

            return hasValidRecords;
        }

        private static bool IsValidParticipantRecord(GameParticipantRecord participantRecord,
            GameFinalization gameFinalization)
        {
            bool isValidRecord = participantRecord != null && HasValidUserAndPoints(participantRecord)
                && Enum.IsDefined(typeof(GameParticipantFinalStatus), participantRecord.FinalStatus);

            if (isValidRecord)
            {
                isValidRecord = HasValidParticipantExit(participantRecord, gameFinalization.EndedAtUtc)
                    && HasValidFinalPosition(participantRecord, gameFinalization.IsAbandoned);
            }

            return isValidRecord;
        }

        private static bool HasValidParticipantExit(GameParticipantRecord participantRecord, DateTime endedAtUtc)
        {
            bool hasLeft = participantRecord.FinalStatus == GameParticipantFinalStatus.Abandoned
                || participantRecord.FinalStatus == GameParticipantFinalStatus.Kicked;
            bool hasExitDate = participantRecord.LeftAtUtc.HasValue;
            bool isDisconnectedWinner = participantRecord.FinalStatus == GameParticipantFinalStatus.Winner
                && hasExitDate;
            bool hasValidExit = hasLeft == hasExitDate || isDisconnectedWinner;

            if (hasValidExit && hasExitDate)
            {
                hasValidExit = participantRecord.LeftAtUtc.Value.Kind == DateTimeKind.Utc
                    && participantRecord.LeftAtUtc.Value <= endedAtUtc;
            }

            if (hasValidExit && hasLeft)
            {
                hasValidExit = participantRecord.Points == ValidationRules.InitialStatisticValue;
            }

            return hasValidExit;
        }

        private static bool HasValidFinalPosition(GameParticipantRecord participantRecord, bool isAbandoned)
        {
            bool hasValidPosition;

            if (isAbandoned)
            {
                bool hasInitialValues = !participantRecord.Position.HasValue
                    && participantRecord.Points == ValidationRules.InitialStatisticValue;
                hasValidPosition = hasInitialValues && IsUnrankedFinalStatus(participantRecord.FinalStatus);
            }
            else
            {
                hasValidPosition = HasRankedPosition(participantRecord);
            }

            return hasValidPosition;
        }

        private static bool HasRankedPosition(GameParticipantRecord participantRecord)
        {
            bool isWinner = participantRecord.FinalStatus == GameParticipantFinalStatus.Winner;
            bool hasRankedPosition = participantRecord.Position.HasValue
                && IsRankedPosition(participantRecord.Position.Value, isWinner)
                && participantRecord.FinalStatus != GameParticipantFinalStatus.Unclassified;

            return hasRankedPosition;
        }

        private static string ConvertFinalStatusToDatabaseValue(GameParticipantFinalStatus participantFinalStatus)
        {
            const string WinnerStatus = "OUTCOME_WINNER";
            const string EliminatedStatus = "OUTCOME_ELIMINATED";
            const string AbandonedStatus = "OUTCOME_ABANDONED";
            const string KickedStatus = "OUTCOME_KICKED";
            string databaseFinalStatus = null;

            if (participantFinalStatus == GameParticipantFinalStatus.Winner)
            {
                databaseFinalStatus = WinnerStatus;
            }
            else if (participantFinalStatus == GameParticipantFinalStatus.Eliminated)
            {
                databaseFinalStatus = EliminatedStatus;
            }
            else if (participantFinalStatus == GameParticipantFinalStatus.Abandoned)
            {
                databaseFinalStatus = AbandonedStatus;
            }
            else if (participantFinalStatus == GameParticipantFinalStatus.Kicked)
            {
                databaseFinalStatus = KickedStatus;
            }

            return databaseFinalStatus;
        }

        private static GameRegistrationResult ResolveRegistration(TLMG_DBEntities context,
            GameRegistration gameRegistration, string gameModeText)
        {
            GameRegistrationResult gameRegistrationResult;
            Guid matchId = gameRegistration.MatchId;
            Game existingGame = (from game in context.Game
                                 where game.match_id == matchId
                                 select game).FirstOrDefault();

            if (existingGame == null)
            {
                gameRegistrationResult = InsertGameWithParticipants(context, gameRegistration, gameModeText);
            }
            else
            {
                gameRegistrationResult = new GameRegistrationResult
                {
                    GameRegistrationStatus = GameRegistrationStatus.RegistrationConflict,
                    GameId = NoGameId
                };

                if (HasMatchingRegistration(existingGame, gameRegistration, gameModeText)
                    && HasMatchingRegisteredParticipants(
                        context, existingGame.id_game, gameRegistration.RegisteredUserIds))
                {
                    gameRegistrationResult.GameRegistrationStatus = GameRegistrationStatus.AlreadyRegistered;
                    gameRegistrationResult.GameId = existingGame.id_game;
                }
                else
                {
                    _log.WarnFormat("Conflicto al registrar la partida {0}.", matchId);
                }
            }

            return gameRegistrationResult;
        }

        private static bool IsConfirmableRegistration(GameRegistrationStatus registrationStatus)
        {
            bool isConfirmableRegistration = registrationStatus == GameRegistrationStatus.Created
                || registrationStatus == GameRegistrationStatus.AlreadyRegistered;

            return isConfirmableRegistration;
        }

        private static bool HasMatchingRegistration(Game existingGame,
            GameRegistration gameRegistration, string gameModeText)
        {
            bool hasMatchingRegistration = HasMatchingGameHeader(existingGame, gameModeText)
                && HasMatchingRegistrationDates(existingGame, gameRegistration);

            return hasMatchingRegistration;
        }

        private static bool HasMatchingRegisteredParticipants(
            TLMG_DBEntities context, int gameId, IReadOnlyList<int> registeredUserIds)
        {
            List<Game_Player> registeredParticipants =
                (from participant in context.Game_Player.Include(nameof(Game_Player.Player))
                 where participant.id_game == gameId && participant.id_player.HasValue
                 select participant).ToList();

            HashSet<int> persistedUserIds = new HashSet<int>();
            bool hasValidParticipants = true;

            for (int participantIndex = 0;
                hasValidParticipants && participantIndex < registeredParticipants.Count;
                participantIndex++)
            {
                Game_Player participant = registeredParticipants[participantIndex];
                hasValidParticipants = HasInitialParticipantState(participant)
                    && participant.Player != null && persistedUserIds.Add(participant.Player.id_user);
            }

            bool hasMatchingParticipants = hasValidParticipants && persistedUserIds.SetEquals(registeredUserIds);

            return hasMatchingParticipants;
        }

        private static GameRegistrationResult InsertGameWithParticipants(
            TLMG_DBEntities context, GameRegistration gameRegistration, string gameModeText)
        {
            GameRegistrationResult gameRegistrationResult = new GameRegistrationResult
            {
                GameRegistrationStatus = GameRegistrationStatus.RegisteredPlayerNotFound,
                GameId = NoGameId
            };

            const int EmptyParticipantCount = 0;
            List<int> registeredUserIds = new List<int>(gameRegistration.RegisteredUserIds);
            List<int> registeredPlayerIds = new List<int>();

            if (registeredUserIds.Count > EmptyParticipantCount)
            {
                registeredPlayerIds = (from player in context.Player
                                       where registeredUserIds.Contains(player.id_user)
                                       select player.id_player).ToList();
            }

            if (registeredPlayerIds.Count == registeredUserIds.Count)
            {
                DateTime startedAtUtc = TruncateToDatabasePrecision(gameRegistration.StartedAtUtc);
                Game newGame = new Game
                {
                    match_id = gameRegistration.MatchId,
                    state = InProgressGameState,
                    mode = gameModeText,
                    lobby_open_date = TruncateToDatabasePrecision(gameRegistration.LobbyOpenedAtUtc),
                    game_start_date = startedAtUtc
                };

                context.Game.Add(newGame);

                foreach (int registeredPlayerId in registeredPlayerIds)
                {
                    Game_Player newParticipant = new Game_Player
                    {
                        Game = newGame,
                        id_player = registeredPlayerId,
                        points_earned = ValidationRules.InitialStatisticValue,
                        joined_at = startedAtUtc
                    };

                    context.Game_Player.Add(newParticipant);
                }

                context.SaveChanges();
                gameRegistrationResult.GameRegistrationStatus = GameRegistrationStatus.Created;
                gameRegistrationResult.GameId = newGame.id_game;
            }

            return gameRegistrationResult;
        }

        private static void CloseGameWithoutPoints(Game game, DateTime closedAtUtc)
        {
            DateTime endingDateUtc = TruncateToDatabasePrecision(closedAtUtc);

            if (game.game_start_date.HasValue && game.game_start_date.Value > endingDateUtc)
            {
                endingDateUtc = game.game_start_date.Value;
            }

            game.state = AbandonedGameState;
            game.game_ending_date = endingDateUtc;

            foreach (Game_Player participant in game.Game_Player)
            {
                if (!participant.left_at.HasValue)
                {
                    DateTime leftAtUtc = endingDateUtc;

                    if (endingDateUtc < participant.joined_at)
                    {
                        leftAtUtc = participant.joined_at;
                    }

                    participant.left_at = leftAtUtc;
                }
            }
        }

        private static DateTime TruncateToDatabasePrecision(DateTime dateTime)
        {
            long preciseTicks = dateTime.Ticks - dateTime.Ticks % TimeSpan.TicksPerMillisecond;
            DateTime preciseDateTime = new DateTime(preciseTicks, dateTime.Kind);

            return preciseDateTime;
        }

        private static bool IsValidRegistration(GameRegistration gameRegistration)
        {
            bool isValidRegistration = gameRegistration != null && HasValidRegistrationContent(gameRegistration);

            if (isValidRegistration)
            {
                isValidRegistration = HasUniqueRegisteredUsers(gameRegistration.RegisteredUserIds);
            }

            return isValidRegistration;
        }

        private static bool HasUniqueRegisteredUsers(IReadOnlyList<int> registeredUserIds)
        {
            bool hasUniqueUsers = true;
            HashSet<int> uniqueUserIds = new HashSet<int>();

            for (int userIndex = 0; hasUniqueUsers && userIndex < registeredUserIds.Count; userIndex++)
            {
                int userId = registeredUserIds[userIndex];
                hasUniqueUsers = userId >= MinimumRegisteredUserId && uniqueUserIds.Add(userId);
            }

            return hasUniqueUsers;
        }

        private static bool TryConvertToModeText(int cardsPerPlayerCount, out string gameModeText)
        {
            const string FourCardsMode = "MODE_FOUR_CARDS";
            const string SixCardsMode = "MODE_SIX_CARDS";
            const string EightCardsMode = "MODE_EIGHT_CARDS";

            bool isValidMode = true;
            gameModeText = null;

            if (cardsPerPlayerCount == ValidationRules.FourCardsPerPlayerCount)
            {
                gameModeText = FourCardsMode;
            }
            else if (cardsPerPlayerCount == ValidationRules.SixCardsPerPlayerCount)
            {
                gameModeText = SixCardsMode;
            }
            else if (cardsPerPlayerCount == ValidationRules.EightCardsPerPlayerCount)
            {
                gameModeText = EightCardsMode;
            }
            else
            {
                isValidMode = false;
            }

            return isValidMode;
        }

        private static bool HasValidFinalizationContent(GameFinalization gameFinalization)
        {
            return gameFinalization.MatchId != Guid.Empty && HasValidFinalizationEnd(gameFinalization);
        }

        private static bool HasValidFinalizationEnd(GameFinalization gameFinalization)
        {
            return gameFinalization.EndedAtUtc.Kind == DateTimeKind.Utc
                && HasValidFinalizationParticipants(gameFinalization);
        }

        private static bool HasValidFinalizationParticipants(GameFinalization gameFinalization)
        {
            return gameFinalization.Participants != null
                && gameFinalization.Participants.Count <= ValidationRules.MaximumPlayersPerMatchCount;
        }

        private static bool IsUnrankedFinalStatus(GameParticipantFinalStatus finalStatus)
        {
            return IsUnclassifiedOrAbandoned(finalStatus) || finalStatus == GameParticipantFinalStatus.Kicked;
        }

        private static bool IsUnclassifiedOrAbandoned(GameParticipantFinalStatus finalStatus)
        {
            return finalStatus == GameParticipantFinalStatus.Unclassified
                || finalStatus == GameParticipantFinalStatus.Abandoned;
        }

        private static bool IsPositionInRange(int position)
        {
            return position >= FirstPosition && position <= ValidationRules.MaximumPlayersPerMatchCount;
        }

        private static bool HasValidRegistrationContent(GameRegistration gameRegistration)
        {
            return gameRegistration.MatchId != Guid.Empty && HasValidRegistrationTimes(gameRegistration)
                && HasValidRegisteredUsers(gameRegistration);
        }

        private static bool HasValidRegistrationTimes(GameRegistration gameRegistration)
        {
            return HasUtcRegistrationTimes(gameRegistration)
                && gameRegistration.LobbyOpenedAtUtc <= gameRegistration.StartedAtUtc;
        }

        private static bool HasUtcRegistrationTimes(GameRegistration gameRegistration)
        {
            return gameRegistration.LobbyOpenedAtUtc.Kind == DateTimeKind.Utc
                && gameRegistration.StartedAtUtc.Kind == DateTimeKind.Utc;
        }

        private static bool HasValidRegisteredUsers(GameRegistration gameRegistration)
        {
            return gameRegistration.RegisteredUserIds != null
                && gameRegistration.RegisteredUserIds.Count <= ValidationRules.MaximumPlayersPerMatchCount;
        }

        private static bool HasNoResult(Game_Player participant)
        {
            return !participant.final_position.HasValue && participant.outcome == null;
        }

        private static bool HasInitialPointsWithoutExit(Game_Player participant)
        {
            return participant.points_earned == ValidationRules.InitialStatisticValue
                && !participant.left_at.HasValue;
        }

        private static bool HasSavedResult(Game_Player participant, GameParticipantRecord participantRecord)
        {
            return participant.final_position == participantRecord.Position
                && participant.points_earned == participantRecord.Points;
        }

        private static bool HasSavedExit(Game_Player participant, GameParticipantRecord participantRecord)
        {
            return participant.outcome == ConvertFinalStatusToDatabaseValue(participantRecord.FinalStatus)
                && participant.left_at == NormalizeExitDate(participantRecord.LeftAtUtc);
        }

        private static bool HasMatchingGameHeader(Game existingGame, string gameModeText)
        {
            return existingGame.state == InProgressGameState && existingGame.mode == gameModeText;
        }

        private static bool HasMatchingRegistrationDates(Game existingGame, GameRegistration gameRegistration)
        {
            return existingGame.lobby_open_date == TruncateToDatabasePrecision(gameRegistration.LobbyOpenedAtUtc)
                && existingGame.game_start_date == TruncateToDatabasePrecision(gameRegistration.StartedAtUtc);
        }

        private static bool HasValidUserAndPoints(GameParticipantRecord participantRecord)
        {
            return participantRecord.UserId >= MinimumRegisteredUserId
                && participantRecord.Points >= ValidationRules.InitialStatisticValue;
        }

        private static bool IsExitAfterJoin(Game_Player participant, DateTime? leftAtUtc)
        {
            return !leftAtUtc.HasValue || leftAtUtc.Value >= participant.joined_at;
        }

        private static bool IsRankedPosition(int position, bool isWinner)
        {
            return IsPositionInRange(position) && isWinner == (position == FirstPosition);
        }
    }
}
