using System;
using System.Collections.Generic;

using log4net;

using TLMG.Domain.Repositories;
using TLMG.Services.Sessions;

namespace TLMG.Services.Lobby
{
    public sealed class MatchStartCoordinator : IMatchStartCoordinator
    {
        private const int EmptyCount = 0;
        private static readonly ILog _log = LogManager.GetLogger(typeof(MatchStartCoordinator));
        private readonly IMatchStartRegistry _matchStartRegistry;
        private readonly IGameHistoryRepository _gameHistoryRepository;
        private readonly object _matchStartLock = new object();
        private bool _isRecoveryComplete;

        public MatchStartCoordinator(
            IMatchStartRegistry matchStartRegistry,
            IGameHistoryRepository gameHistoryRepository)
        {
            _matchStartRegistry = matchStartRegistry;
            _gameHistoryRepository = gameHistoryRepository;
        }

        public bool RecoverInterruptedMatches()
        {
            bool wasRecoverySuccessful;

            lock (_matchStartLock)
            {
                wasRecoverySuccessful = RecoverInterruptedMatchesInLock();
            }

            return wasRecoverySuccessful;
        }

        public LobbyMembershipChange RequestMatchStart(
            SessionChannelCaller caller, int roomId, long countdownId)
        {
            LobbyMembershipChange lobbyMembershipChange;

            lock (_matchStartLock)
            {
                MatchStartPreparation matchStartPreparation =
                    _matchStartRegistry.PrepareMatchStart(caller, roomId, countdownId);
                lobbyMembershipChange = matchStartPreparation.LobbyMembershipChange;

                if (matchStartPreparation.GameRegistration != null)
                {
                    GameRegistrationResult registrationResult = new GameRegistrationResult
                    {
                        GameRegistrationStatus = GameRegistrationStatus.DataFailure
                    };

                    if (RecoverInterruptedMatchesInLock())
                    {
                        ReconcileCancelledStartsInLock();
                        registrationResult = _gameHistoryRepository.RegisterStartedMatch(
                            matchStartPreparation.GameRegistration);
                    }

                    lobbyMembershipChange = _matchStartRegistry.CompleteMatchStart(
                        caller, matchStartPreparation, registrationResult);

                    if (lobbyMembershipChange.RecipientCallbacks.Count == EmptyCount)
                    {
                        ReconcileCancelledStartsInLock();
                    }
                }
                else if (lobbyMembershipChange.Status == LobbyChangeStatus.Applied)
                {
                    ReconcileCancelledStartsInLock();
                }
            }

            return lobbyMembershipChange;
        }

        public void ReconcileCancelledStarts()
        {
            if (_matchStartRegistry.FindCancelledMatchIds().Count != EmptyCount)
            {
                lock (_matchStartLock)
                {
                    ReconcileCancelledStartsInLock();
                }
            }
        }

        private bool RecoverInterruptedMatchesInLock()
        {
            if (!_isRecoveryComplete)
            {
                _isRecoveryComplete = _gameHistoryRepository.RecoverInterruptedMatches();
            }

            return _isRecoveryComplete;
        }

        private void ReconcileCancelledStartsInLock()
        {
            IReadOnlyList<Guid> cancelledMatchIds =
                _matchStartRegistry.FindCancelledMatchIds();

            bool canContinue = true;

            for (int matchIndex = 0; canContinue && matchIndex < cancelledMatchIds.Count; matchIndex++)
            {
                Guid matchId = cancelledMatchIds[matchIndex];
                canContinue = _gameHistoryRepository.AbandonUnpublishedMatch(matchId);

                if (canContinue)
                {
                    _matchStartRegistry.ConfirmCancelledMatch(matchId);
                }
                else
                {
                    _log.WarnFormat("No se pudo conciliar el estado de la partida cancelada {0}.", matchId);
                }
            }
        }
    }
}
