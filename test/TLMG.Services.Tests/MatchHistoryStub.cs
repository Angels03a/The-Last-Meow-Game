using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;
using TLMG.Services.Lobby;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    internal sealed class MatchHistoryStub : IGameHistoryRepository
    {
        private readonly Dictionary<Guid, int> _gameIds = new Dictionary<Guid, int>();
        private readonly HashSet<Guid> _finished = new HashSet<Guid>();
        private int _lastGameId;

        internal GameFinalizationStatus? NextFinalizationFailure { get; set; }
        internal Action<Guid> AfterRegistration { get; set; }
        internal List<Guid> Registrations { get; } = new List<Guid>();
        internal List<GameFinalization> Finalizations { get; } = new List<GameFinalization>();
        internal List<Guid> Cancellations { get; } = new List<Guid>();
        internal bool? IsRecoverySuccessful { get; set; }
        internal int RecoveryAttempts { get; private set; }

        internal static MatchStartCoordinator CreateCoordinator(SessionRegistry registry)
        {
            MatchHistoryStub history = new MatchHistoryStub();
            return history.CreateCoordinatorFor(registry);
        }

        internal MatchStartCoordinator CreateCoordinatorFor(SessionRegistry registry)
        {
            registry.ConfigureMatchHistory(this);
            return new MatchStartCoordinator(registry, this);
        }

        public GameRegistrationResult RegisterStartedMatch(GameRegistration registration)
        {
            GameRegistrationResult result = new GameRegistrationResult
            {
                GameRegistrationStatus = GameRegistrationStatus.InvalidRegistration
            };
            if (registration != null && registration.MatchId != Guid.Empty)
            {
                if (_gameIds.TryGetValue(registration.MatchId, out int gameId))
                {
                    result.GameRegistrationStatus = GameRegistrationStatus.AlreadyRegistered;
                    result.GameId = gameId;
                }
                else
                {
                    _lastGameId++;
                    _gameIds.Add(registration.MatchId, _lastGameId);
                    result.GameRegistrationStatus = GameRegistrationStatus.Created;
                    result.GameId = _lastGameId;
                }

                Registrations.Add(registration.MatchId);
                AfterRegistration?.Invoke(registration.MatchId);
            }

            return result;
        }

        public GameFinalizationStatus FinalizeMatch(GameFinalization gameFinalization)
        {
            Finalizations.Add(gameFinalization);
            GameFinalizationStatus status = GameFinalizationStatus.InvalidFinalization;
            GameFinalizationStatus? failure = NextFinalizationFailure;
            NextFinalizationFailure = null;
            if (failure == GameFinalizationStatus.DataFailure || failure == GameFinalizationStatus.FinalizationConflict)
            {
                status = failure.Value;
            }
            else if (gameFinalization != null && _gameIds.ContainsKey(gameFinalization.MatchId))
            {
                status = GameFinalizationStatus.AlreadySaved;
                if (_finished.Add(gameFinalization.MatchId))
                {
                    status = GameFinalizationStatus.Saved;
                }
            }

            return status;
        }

        public bool AbandonUnpublishedMatch(Guid matchId)
        {
            Cancellations.Add(matchId);
            bool wasMatchCancellationReconciled = matchId != Guid.Empty && !_finished.Contains(matchId);

            if (wasMatchCancellationReconciled)
            {
                _gameIds.Remove(matchId);
            }

            return wasMatchCancellationReconciled;
        }

        public bool RecoverInterruptedMatches()
        {
            RecoveryAttempts++;
            bool wasRecoverySuccessful = _gameIds.Count == 0;

            if (IsRecoverySuccessful.HasValue)
            {
                wasRecoverySuccessful = IsRecoverySuccessful.Value;
            }

            return wasRecoverySuccessful;
        }
    }
}
