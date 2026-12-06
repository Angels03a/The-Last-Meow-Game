using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Sessions
{
    internal static class GameFinalizationBuilder
    {
        internal static bool TryPopulateParticipantRecords(MatchState matchState, IReadOnlyList<int> guestUserIds,
            GameFinalization gameFinalization)
        {
            IReadOnlyList<PlayerStanding> standings = Array.Empty<PlayerStanding>();
            bool canBuildRecords = gameFinalization.IsAbandoned
                || TryGetFinalStandings(matchState, guestUserIds, out standings);

            List<GameParticipantRecord> records = new List<GameParticipantRecord>();
            for (int index = 0; canBuildRecords && index < matchState.Players.Count; index++)
            {
                MatchPlayer player = matchState.Players[index];
                if (!guestUserIds.Contains(player.PlayerId))
                {
                    GameParticipantFinalStatus status = ResolveParticipantFinalStatus(
                        matchState, player, gameFinalization.IsAbandoned);
                    PlayerStanding standing = standings.FirstOrDefault(row => row.PlayerId == player.PlayerId);
                    canBuildRecords = HasStandingOrAbandonment(gameFinalization, standing)
                        && HasResolvedExit(player, status);
                    if (canBuildRecords)
                    {
                        records.Add(CreateParticipantRecord(player, standing, status));
                    }
                }
            }

            if (canBuildRecords)
            {
                gameFinalization.Participants = records.AsReadOnly();
            }

            return canBuildRecords;
        }

        private static bool TryGetFinalStandings(MatchState matchState, IReadOnlyList<int> guestUserIds,
            out IReadOnlyList<PlayerStanding> standings)
        {
            FinalStandings result = FinalStandings.CalculateFromMatch(matchState, guestUserIds);
            standings = result?.Standings;
            bool wasCalculated = IsCalculated(result) && standings != null;

            return wasCalculated;
        }

        private static GameParticipantRecord CreateParticipantRecord(MatchPlayer player, PlayerStanding standing,
            GameParticipantFinalStatus finalStatus)
        {
            GameParticipantRecord participantRecord = new GameParticipantRecord
            {
                UserId = player.PlayerId,
                Points = ValidationRules.InitialStatisticValue,
                FinalStatus = finalStatus
            };

            if (standing != null)
            {
                participantRecord.Position = standing.Position;
                participantRecord.Points = standing.Points;
            }

            if (player.HasLeftMatch)
            {
                participantRecord.LeftAtUtc = player.Exit.EffectiveAtUtc;
            }

            return participantRecord;
        }

        private static GameParticipantFinalStatus ResolveParticipantFinalStatus(MatchState matchState,
            MatchPlayer player, bool isAbandoned)
        {
            GameParticipantFinalStatus participantFinalStatus = GameParticipantFinalStatus.Unclassified;

            if (!isAbandoned && ReferenceEquals(matchState.Winner, player))
            {
                participantFinalStatus = GameParticipantFinalStatus.Winner;
            }
            else if (player.HasLeftMatch)
            {
                PlayerExitCause cause = player.Exit.Cause;

                if (cause == PlayerExitCause.Voluntary)
                {
                    participantFinalStatus = GameParticipantFinalStatus.Abandoned;
                }
                else if (IsKickedExitCause(cause))
                {
                    participantFinalStatus = GameParticipantFinalStatus.Kicked;
                }
            }
            else if (!isAbandoned)
            {
                if (player.IsEliminated)
                {
                    participantFinalStatus = GameParticipantFinalStatus.Eliminated;
                }
                else
                {
                    participantFinalStatus = GameParticipantFinalStatus.Survivor;
                }
            }

            return participantFinalStatus;
        }

        private static bool IsKickedExitCause(PlayerExitCause cause)
        {
            bool isKicked = cause == PlayerExitCause.Disconnection || cause == PlayerExitCause.VotedOut;

            if (!isKicked)
            {
                isKicked = cause == PlayerExitCause.Sanctioned;
            }

            return isKicked;
        }

        private static bool HasStandingOrAbandonment(GameFinalization gameFinalization, PlayerStanding standing)
        {
            return gameFinalization.IsAbandoned || standing != null;
        }

        private static bool HasResolvedExit(MatchPlayer player, GameParticipantFinalStatus status)
        {
            return !player.HasLeftMatch || status != GameParticipantFinalStatus.Unclassified;
        }

        private static bool IsCalculated(FinalStandings result)
        {
            return result != null && result.Status == FinalStandingsStatus.Calculated;
        }
    }
}
