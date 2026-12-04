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
            HashSet<int> guestIds = ValidateGuests(match, guestPlayerIds);
            FinalStandings finalStandings;

            if (match.Phase != RoundPhase.MatchFinished)
            {
                finalStandings = new FinalStandings(FinalStandingsStatus.MatchNotFinished, new List<PlayerStanding>());
            }
            else
            {
                finalStandings = new FinalStandings(FinalStandingsStatus.Calculated, CreateStandings(match, guestIds));
            }

            return finalStandings;
        }

        public static int CalculatePoints(int position, int countedPlayerCount, MatchModeRules modeRules)
        {
            ValidatePointsArguments(position, countedPlayerCount, modeRules);
            int bonusPoints = SelectBonusPoints(modeRules, position == FirstPosition);
            int points = AddBasePoints(position, countedPlayerCount, bonusPoints);

            return points;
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
                .Where(player => player.HasLeftMatch)
                .OrderByDescending(player => player.Exit.EffectiveAtUtc)
                .ThenByDescending(player => player.Exit.StartedAtUtc));

            return playersByPosition;
        }

        private static IReadOnlyList<PlayerStanding> CreateStandings(MatchState match, HashSet<int> guestIds)
        {
            List<MatchPlayer> playersByPosition = OrderPlayersByPosition(match);
            List<PlayerStanding> standings = new List<PlayerStanding>();
            int countedPlayerCount = match.Players.Count(player => !player.HasLeftMatch);

            foreach (MatchPlayer player in playersByPosition)
            {
                int position = standings.Count + FirstPosition;
                int points = GuestPoints;

                if (!player.HasLeftMatch && !guestIds.Contains(player.PlayerId))
                {
                    ValidatePointsArguments(position, countedPlayerCount, match.ModeRules);
                    int bonusPoints = SelectBonusPoints(match.ModeRules, ReferenceEquals(player, match.Winner));
                    points = AddBasePoints(position, countedPlayerCount, bonusPoints);
                }

                standings.Add(new PlayerStanding(player.PlayerId, position, points));
            }

            return standings.AsReadOnly();
        }

        private static HashSet<int> ValidateGuests(MatchState match, IEnumerable<int> guestPlayerIds)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            if (guestPlayerIds == null)
            {
                throw new ArgumentNullException(nameof(guestPlayerIds));
            }

            HashSet<int> guestIds = new HashSet<int>(guestPlayerIds);

            if (!guestIds.IsSubsetOf(match.Players.Select(player => player.PlayerId)))
            {
                throw new ArgumentException("Un invitado no es jugador de la partida.", nameof(guestPlayerIds));
            }

            return guestIds;
        }

        private static void ValidatePointsArguments(int position, int countedPlayerCount, MatchModeRules modeRules)
        {
            if (modeRules == null)
            {
                throw new ArgumentNullException(nameof(modeRules));
            }

            bool hasValidCount = countedPlayerCount >= FirstPosition
                && countedPlayerCount <= ValidationRules.MaximumPlayersPerMatchCount;

            if (!hasValidCount)
            {
                throw new ArgumentOutOfRangeException(nameof(countedPlayerCount));
            }

            if (position < FirstPosition || position > countedPlayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(position));
            }
        }
    }
}
