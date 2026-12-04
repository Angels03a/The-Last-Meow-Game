using System;
using System.Collections.Generic;
using System.Linq;

using log4net;

using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private static readonly ILog _matchFinalizationLog = LogManager.GetLogger(typeof(SessionRegistry));
        private readonly object _matchFinalizationLock = new object();
        private readonly Dictionary<Guid, GameFinalization> _pendingMatchFinalizations =
            new Dictionary<Guid, GameFinalization>();
        private IGameHistoryRepository _gameHistoryRepository;

        public void ConfigureMatchHistory(IGameHistoryRepository gameHistoryRepository)
        {
            _gameHistoryRepository = gameHistoryRepository;
        }

        private void QueueMatchFinalizationInLock(MatchRecord matchRecord, bool isRoomRemoved = false)
        {
            bool isMatchFinished = matchRecord.MatchState.Phase == RoundPhase.MatchFinished;

            if (!matchRecord.HasQueuedFinalization && (isMatchFinished || isRoomRemoved))
            {
                GameFinalization gameFinalization = new GameFinalization
                {
                    MatchId = matchRecord.MatchId,
                    EndedAtUtc = _readUtcNow(),
                    IsAbandoned = !isMatchFinished || matchRecord.MatchState.Winner == null,
                    Participants = Array.Empty<GameParticipantRecord>()
                };

                if (GameFinalizationBuilder.TryPopulateParticipantRecords(
                    matchRecord.MatchState, matchRecord.GuestUserIds, gameFinalization))
                {
                    _pendingMatchFinalizations.Add(gameFinalization.MatchId, gameFinalization);
                    matchRecord.HasQueuedFinalization = true;
                }
                else
                {
                    _matchFinalizationLog.ErrorFormat(
                        "La clasificación final de la partida {0} es inválida.", matchRecord.MatchId);
                }
            }
        }

        private void PersistPendingMatchFinalizations()
        {
            bool hasPendingFinalizations;

            lock (_sessionsLock)
            {
                hasPendingFinalizations = _pendingMatchFinalizations.Count > EmptyCount;
            }

            if (hasPendingFinalizations)
            {
                if (_gameHistoryRepository == null)
                {
                    _matchFinalizationLog.Error("El repositorio del historial de partidas no está configurado.");
                }
                else
                {
                    lock (_matchFinalizationLock)
                    {
                        List<GameFinalization> pendingFinalizations;

                        lock (_sessionsLock)
                        {
                            pendingFinalizations = (from finalization in _pendingMatchFinalizations.Values
                                                    orderby finalization.EndedAtUtc, finalization.MatchId
                                                    select finalization).ToList();
                        }

                        bool canContinue = true;

                        for (int finalizationIndex = 0;
                            canContinue && finalizationIndex < pendingFinalizations.Count;
                            finalizationIndex++)
                        {
                            canContinue = PersistMatchFinalization(pendingFinalizations[finalizationIndex]);
                        }
                    }
                }
            }
        }

        private bool PersistMatchFinalization(GameFinalization gameFinalization)
        {
            GameFinalizationStatus finalizationStatus = _gameHistoryRepository.FinalizeMatch(gameFinalization);
            bool canContinue = false;

            if (finalizationStatus == GameFinalizationStatus.Saved
                || finalizationStatus == GameFinalizationStatus.AlreadySaved)
            {
                lock (_sessionsLock)
                {
                    _pendingMatchFinalizations.Remove(gameFinalization.MatchId);
                }

                canContinue = true;
            }
            else if (finalizationStatus == GameFinalizationStatus.InvalidFinalization
                || finalizationStatus == GameFinalizationStatus.FinalizationConflict)
            {
                _matchFinalizationLog.ErrorFormat("Se rechazó la finalización de la partida {0}: {1}.",
                    gameFinalization.MatchId, finalizationStatus);
                canContinue = true;
            }
            else
            {
                _matchFinalizationLog.ErrorFormat("No se pudo guardar la finalización de la partida {0}: {1}.",
                    gameFinalization.MatchId, finalizationStatus);
            }

            return canContinue;
        }
    }
}