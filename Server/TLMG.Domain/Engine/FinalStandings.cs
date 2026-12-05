using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Engine
{
    public sealed class FinalStandings
    {
        private const int FirstPosition = 1;
        private const int BasePointsOffset = 1;
        private const int MinimumPoints = 0;
        private const int GuestPoints = 0;

        private FinalStandings(FinalStandingsStatus status, IReadOnlyList<PlayerStanding> standings)
        {
            Status = status;
            Standings = standings;
        }

        public FinalStandingsStatus Status { get; }

        public IReadOnlyList<PlayerStanding> Standings { get; }

        public static FinalStandings CalculateFromMatch(MatchState match, IEnumerable<int> guestPlayerIds)
        {
            FinalStandingsStatus status = ValidateGuests(match, guestPlayerIds, out HashSet<int> guestIds);
            IReadOnlyList<PlayerStanding> standings = new List<PlayerStanding>();

            if (status == FinalStandingsStatus.Calculated)
            {
                status = ValidateRankableMatch(match);
            }

            if (status == FinalStandingsStatus.Calculated)
            {
                status = CreateStandings(match, guestIds, out standings);
            }

            return new FinalStandings(status, standings);
        }

        public static (FinalStandingsStatus Status, int Points) CalculatePoints(int position,
            int countedPlayerCount, MatchModeRules modeRules)
        {
            FinalStandingsStatus status = ValidatePointsArguments(position, countedPlayerCount, modeRules);
            int points = MinimumPoints;

            if (status == FinalStandingsStatus.Calculated)
            {
                int bonusPoints = SelectBonusPoints(modeRules, position == FirstPosition);
                points = AddBasePoints(position, countedPlayerCount, bonusPoints);
            }

            return (status, points);
        }

        private static int SelectBonusPoints(MatchModeRules modeRules, bool isWinner)
        {
            int bonusPoints = modeRules.NonWinnerBonusPoints;

            if (isWinner)
            {
                bonusPoints = modeRules.WinnerBonusPoints;
            }

            return bonusPoints;
        }

        private static int AddBasePoints(int position, int countedPlayerCount, int bonusPoints)
        {
            int basePoints = Math.Max(ValidationRules.MinimumBasePoints, countedPlayerCount - BasePointsOffset);
            int points = Math.Max(MinimumPoints, basePoints - (position - FirstPosition) + bonusPoints);

            return points;
        }

        private static List<MatchPlayer> OrderPlayersByPosition(MatchState match)
        {
            List<MatchPlayer> playersByPosition = new List<MatchPlayer>();
            if (match.Winner != null)
            {
                playersByPosition.Add(match.Winner);
            }

            playersByPosition.AddRange(match.Players
                .Where(player => player.IsInPlay && !ReferenceEquals(player, match.Winner))
                .OrderByDescending(player => player.SuccessfulChallengeCount)
                .ThenByDescending(player => player.Lives)
                .ThenBy(player => player.LastSuccessfulChallengeSequence));
            playersByPosition.AddRange(match.EliminatedPlayers.Reverse());
            playersByPosition.AddRange(match.Players
                .Where(player => player.HasLeftMatch && !ReferenceEquals(player, match.Winner))
                .OrderByDescending(player => player.Exit.EffectiveAtUtc)
                .ThenByDescending(player => player.Exit.StartedAtUtc));

            return playersByPosition;
        }

        private static FinalStandingsStatus CreateStandings(MatchState match, HashSet<int> guestIds,
            out IReadOnlyList<PlayerStanding> standings)
        {
            List<MatchPlayer> playersByPosition = OrderPlayersByPosition(match);
            List<PlayerStanding> calculatedStandings = new List<PlayerStanding>();
            int countedPlayerCount = match.Players.Count(player => IsCountedPlayer(match, player));
            FinalStandingsStatus status = FinalStandingsStatus.NotCalculated;
            bool hasValidStandings = true;
            int playerIndex = 0;

            while (hasValidStandings && playerIndex < playersByPosition.Count)
            {
                MatchPlayer player = playersByPosition[playerIndex];
                int position = calculatedStandings.Count + FirstPosition;
                int points = GuestPoints;

                if (IsCountedPlayer(match, player) && !guestIds.Contains(player.PlayerId))
                {
                    FinalStandingsStatus pointsStatus =
                        ValidatePointsArguments(position, countedPlayerCount, match.ModeRules);
                    hasValidStandings = pointsStatus == FinalStandingsStatus.Calculated;

                    if (hasValidStandings)
                    {
                        int bonusPoints = SelectBonusPoints(match.ModeRules, ReferenceEquals(player, match.Winner));
                        points = AddBasePoints(position, countedPlayerCount, bonusPoints);
                    }
                    else
                    {
                        status = pointsStatus;
                    }
                }

                if (hasValidStandings)
                {
                    calculatedStandings.Add(new PlayerStanding(player.PlayerId, position, points));
                }

                playerIndex++;
            }

            standings = new List<PlayerStanding>();

            if (hasValidStandings)
            {
                status = FinalStandingsStatus.Calculated;
                standings = calculatedStandings.AsReadOnly();
            }

            return status;
        }

        private static FinalStandingsStatus ValidateRankableMatch(MatchState match)
        {
            FinalStandingsStatus status = FinalStandingsStatus.Calculated;

            if (match.Phase != RoundPhase.MatchFinished)
            {
                status = FinalStandingsStatus.MatchNotFinished;
            }
            else if (match.WasCancelledByDisconnections)
            {
                status = FinalStandingsStatus.MatchCancelled;
            }

            return status;
        }

        private static bool IsCountedPlayer(MatchState match, MatchPlayer player)
        {
            bool isCounted = !player.HasLeftMatch || ReferenceEquals(player, match.Winner);

            return isCounted;
        }

        private static FinalStandingsStatus ValidateGuests(MatchState match, IEnumerable<int> guestPlayerIds,
            out HashSet<int> guestIds)
        {
            FinalStandingsStatus status;
            guestIds = new HashSet<int>();

            if (match == null)
            {
                status = FinalStandingsStatus.MissingMatch;
            }
            else if (guestPlayerIds == null)
            {
                status = FinalStandingsStatus.MissingGuestPlayerIds;
            }
            else
            {
                guestIds.UnionWith(guestPlayerIds);
                status = FinalStandingsStatus.GuestNotInMatch;

                if (guestIds.IsSubsetOf(match.Players.Select(player => player.PlayerId)))
                {
                    status = FinalStandingsStatus.Calculated;
                }
            }

            return status;
        }

        private static FinalStandingsStatus ValidatePointsArguments(int position, int countedPlayerCount,
            MatchModeRules modeRules)
        {
            FinalStandingsStatus status;
            bool hasValidCount = countedPlayerCount >= FirstPosition
                && countedPlayerCount <= ValidationRules.MaximumPlayersPerMatchCount;
            bool hasValidPosition = position >= FirstPosition && position <= countedPlayerCount;

            if (modeRules == null)
            {
                status = FinalStandingsStatus.MissingModeRules;
            }
            else if (!hasValidCount)
            {
                status = FinalStandingsStatus.InvalidCountedPlayerCount;
            }
            else if (!hasValidPosition)
            {
                status = FinalStandingsStatus.InvalidPosition;
            }
            else
            {
                status = FinalStandingsStatus.Calculated;
            }

            return status;
        }
    }
}
