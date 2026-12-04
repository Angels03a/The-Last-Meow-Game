using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class FinalStandingsTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int PlayerDId = 4;
        private const int PlayerEId = 5;
        private const int PlayerFId = 6;
        private const int PlayerR1Id = 1;
        private const int GuestPlayerId = 2;
        private const int PlayerR2Id = 3;
        private const int PlayerR3Id = 4;
        private const int UnknownPlayerId = 99;
        private const int OneCardBet = 1;
        private const int FirstCardIndex = 0;
        private const int NoChallenges = 0;
        private const int OneChallenge = 1;
        private const int ThreeChallenges = 3;
        private const int ThreeLives = 3;
        private const int FourLives = 4;
        private const int FiveLives = 5;
        private const int FirstPosition = 1;
        private const int NoPoints = 0;
        private const int ZeroPosition = 0;
        private const int ThreeCountedPlayers = 3;
        private const int FourCountedPlayers = 4;
        private const int NoCountedPlayers = 0;
        private const int SevenCountedPlayers = 7;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _nowUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly int[] _noGuests = new int[0];

        [Fact]
        public void CalculateFromMatch_RulesExampleOneWithThreePlayers_Pays3And1And0()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            WinChallenge(match, PlayerAId);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(FinalStandingsStatus.Calculated, finalStandings.Status);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId }, new[] { 3, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_RulesExampleTwoWithSixPlayersInEightCardMode_Pays8To2()
        {
            MatchState match = CreateSixPlayerMatch();
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId, PlayerFId },
                new[] { 8, 6, 5, 4, 3, 2 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE51WithSixPlayers_RanksByChallengesLivesSequenceAndTurn()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId,
                PlayerFId);
            LoseCardsUntilLives(match, PlayerBId, FiveLives);
            WinChallenge(match, PlayerBId);
            LoseCardsUntilLives(match, PlayerDId, ThreeLives);
            WinChallenge(match, PlayerDId);
            LoseCardsUntilLives(match, PlayerCId, FiveLives);
            WinChallenge(match, PlayerCId);
            LoseCardsUntilLives(match, PlayerEId, FourLives);
            LoseCardsUntilLives(match, PlayerFId, FourLives);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);
            int[] survivorIds = { PlayerBId, PlayerCId, PlayerDId, PlayerEId, PlayerFId };

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(new[] { 1, 1, 1, 0, 0 },
                survivorIds.Select(playerId => GetPlayer(match, playerId).SuccessfulChallengeCount));
            Assert.Equal(new[] { 5, 5, 3, 4, 4 }, survivorIds.Select(playerId => GetPlayer(match, playerId).Lives));
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId, PlayerFId },
                new[] { 7, 5, 4, 3, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_SurvivorWithMoreChallenges_RanksAboveEarlierTurn()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 4, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_SurvivorsWithEqualChallenges_RankByMoreLives()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LoseCardOnOwnCat(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 4, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_SurvivorsWithEqualChallengesAndLives_RankByEarlierSequence()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            WinChallenge(match, PlayerCId);
            WinChallenge(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(GetPlayer(match, PlayerBId).Lives, GetPlayer(match, PlayerCId).Lives);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId, PlayerDId }, new[] { 5, 3, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE52WithTwoEliminated_RanksLaterEliminationHigher()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerBId);
            EliminateOnOwnCat(match, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(new[] { PlayerBId, PlayerCId }, match.EliminatedPlayers.Select(player => player.PlayerId));
            Assert.Equal(NoChallenges, GetPlayer(match, PlayerDId).SuccessfulChallengeCount);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerDId, PlayerCId, PlayerBId }, new[] { 4, 2, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_LastSurvivorWinsWithOneChallenge_Pays3And1And0()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            EliminateOnOwnCat(match, PlayerBId);
            WinChallenge(match, PlayerCId);
            EliminateOnOwnCat(match, PlayerAId);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(OneChallenge, match.Winner.SuccessfulChallengeCount);
            AssertStandings(finalStandings, new[] { PlayerCId, PlayerAId, PlayerBId }, new[] { 3, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE54WithSixPlayersInEightCardMode_Pays8To2()
        {
            MatchState match = CreateSixPlayerMatch();
            EliminateOnOwnCat(match, PlayerFId);
            EliminateOnOwnCat(match, PlayerEId);
            WinChallenges(match, PlayerBId, ThreeChallenges);
            WinChallenge(match, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);
            int[] survivorIds = { PlayerBId, PlayerCId, PlayerDId };

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(new[] { PlayerFId, PlayerEId }, match.EliminatedPlayers.Select(player => player.PlayerId));
            Assert.Equal(new[] { 3, 1, 0 },
                survivorIds.Select(playerId => GetPlayer(match, playerId).SuccessfulChallengeCount));
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId, PlayerFId },
                new[] { 8, 6, 5, 4, 3, 2 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE53WithGuestInSecondPlace_CountsGuestForBaseAndPaysZero()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerR1Id, GuestPlayerId, PlayerR2Id, PlayerR3Id);
            EliminateOnOwnCat(match, PlayerR3Id);
            LoseCardsUntilLives(match, GuestPlayerId, FiveLives);
            WinChallenge(match, GuestPlayerId);
            LoseCardsUntilLives(match, PlayerR2Id, FourLives);
            WinChallenges(match, PlayerR1Id, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { GuestPlayerId });

            Assert.Equal(OneChallenge, GetPlayer(match, GuestPlayerId).SuccessfulChallengeCount);
            Assert.Equal(FiveLives, GetPlayer(match, GuestPlayerId).Lives);
            Assert.Equal(NoChallenges, GetPlayer(match, PlayerR2Id).SuccessfulChallengeCount);
            Assert.Equal(FourLives, GetPlayer(match, PlayerR2Id).Lives);
            Assert.True(GetPlayer(match, PlayerR3Id).IsEliminated);
            AssertStandings(finalStandings, new[] { PlayerR1Id, GuestPlayerId, PlayerR2Id, PlayerR3Id },
                new[] { 5, 0, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_GuestWins_GetsFirstPositionWithZeroPoints()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerAId });

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId }, new[] { 0, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_WithRepeatedGuest_CountsGuestOnce()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerBId, PlayerBId });

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId }, new[] { 4, 0, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_WithEmptyGuests_PaysEveryPosition()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new List<int>());

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId }, new[] { 4, 2, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_WhenMatchNotFinished_ReturnsMatchNotFinishedWithoutStandings()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(FinalStandingsStatus.MatchNotFinished, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Null(match.Winner);
            Assert.Equal(OneChallenge, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
        }

        [Fact]
        public void CalculateFromMatch_WithNullGuests_ReturnsMissingGuestPlayerIdsWithoutStandings()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, null);

            Assert.Equal(FinalStandingsStatus.MissingGuestPlayerIds, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }

        [Fact]
        public void CalculateFromMatch_WithNullGuestsAndUnfinishedMatch_ReturnsMissingGuestPlayerIds()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, null);

            Assert.Equal(FinalStandingsStatus.MissingGuestPlayerIds, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }

        [Fact]
        public void CalculateFromMatch_WithNullMatchAndValidGuests_ReturnsMissingMatchWithoutStandings()
        {
            MatchState match = null;

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(FinalStandingsStatus.MissingMatch, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }

        [Fact]
        public void CalculateFromMatch_WithNullMatch_ReturnsMissingMatchWithoutStandings()
        {
            MatchState match = null;

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, null);

            Assert.Equal(FinalStandingsStatus.MissingMatch, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }

        [Fact]
        public void CalculateFromMatch_WithGuestOutsideMatch_ReturnsGuestNotInMatchWithoutStandings()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { UnknownPlayerId });

            Assert.Equal(FinalStandingsStatus.GuestNotInMatch, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
        }

        [Fact]
        public void CalculateFromMatch_WithGuestOutsideUnfinishedMatch_ReturnsGuestNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { UnknownPlayerId });

            Assert.Equal(FinalStandingsStatus.GuestNotInMatch, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }

        [Theory]
        [InlineData(1, 1, 3)]
        [InlineData(2, 1, 3)]
        [InlineData(2, 2, 1)]
        [InlineData(3, 1, 3)]
        [InlineData(3, 2, 1)]
        [InlineData(3, 3, 0)]
        [InlineData(4, 1, 4)]
        [InlineData(4, 2, 2)]
        [InlineData(4, 3, 1)]
        [InlineData(4, 4, 0)]
        [InlineData(5, 1, 5)]
        [InlineData(5, 2, 3)]
        [InlineData(5, 3, 2)]
        [InlineData(5, 4, 1)]
        [InlineData(5, 5, 0)]
        [InlineData(6, 1, 6)]
        [InlineData(6, 2, 4)]
        [InlineData(6, 3, 3)]
        [InlineData(6, 4, 2)]
        [InlineData(6, 5, 1)]
        [InlineData(6, 6, 0)]
        public void CalculatePoints_ForFourCardsModeCountedPlayerCountAndPosition_ReturnsRulesPoints(
            int countedPlayerCount, int position, int expectedPoints)
        {
            int points = CalculateModePoints(FourCardsPerPlayer, countedPlayerCount, position);

            Assert.Equal(expectedPoints, points);
        }

        [Theory]
        [InlineData(1, 1, 4)]
        [InlineData(2, 1, 4)]
        [InlineData(2, 2, 2)]
        [InlineData(3, 1, 4)]
        [InlineData(3, 2, 2)]
        [InlineData(3, 3, 1)]
        [InlineData(4, 1, 5)]
        [InlineData(4, 2, 3)]
        [InlineData(4, 3, 2)]
        [InlineData(4, 4, 1)]
        [InlineData(5, 1, 6)]
        [InlineData(5, 2, 4)]
        [InlineData(5, 3, 3)]
        [InlineData(5, 4, 2)]
        [InlineData(5, 5, 1)]
        [InlineData(6, 1, 7)]
        [InlineData(6, 2, 5)]
        [InlineData(6, 3, 4)]
        [InlineData(6, 4, 3)]
        [InlineData(6, 5, 2)]
        [InlineData(6, 6, 1)]
        public void CalculatePoints_ForSixCardsModeCountedPlayerCountAndPosition_ReturnsRulesPoints(
            int countedPlayerCount, int position, int expectedPoints)
        {
            int points = CalculateModePoints(SixCardsPerPlayer, countedPlayerCount, position);

            Assert.Equal(expectedPoints, points);
        }

        [Theory]
        [InlineData(1, 1, 5)]
        [InlineData(2, 1, 5)]
        [InlineData(2, 2, 3)]
        [InlineData(3, 1, 5)]
        [InlineData(3, 2, 3)]
        [InlineData(3, 3, 2)]
        [InlineData(4, 1, 6)]
        [InlineData(4, 2, 4)]
        [InlineData(4, 3, 3)]
        [InlineData(4, 4, 2)]
        [InlineData(5, 1, 7)]
        [InlineData(5, 2, 5)]
        [InlineData(5, 3, 4)]
        [InlineData(5, 4, 3)]
        [InlineData(5, 5, 2)]
        [InlineData(6, 1, 8)]
        [InlineData(6, 2, 6)]
        [InlineData(6, 3, 5)]
        [InlineData(6, 4, 4)]
        [InlineData(6, 5, 3)]
        [InlineData(6, 6, 2)]
        public void CalculatePoints_ForEightCardsModeCountedPlayerCountAndPosition_ReturnsRulesPoints(
            int countedPlayerCount, int position, int expectedPoints)
        {
            int points = CalculateModePoints(EightCardsPerPlayer, countedPlayerCount, position);

            Assert.Equal(expectedPoints, points);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        public void CalculatePoints_ForLastPositionInFourCardMode_ReturnsZeroAndNeverNegative(int countedPlayerCount)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(countedPlayerCount, countedPlayerCount, modeRules);

            Assert.Equal(FinalStandingsStatus.Calculated, result.Status);
            Assert.Equal(NoPoints, result.Points);
        }

        [Theory]
        [InlineData(ZeroPosition)]
        [InlineData(FourCountedPlayers)]
        public void CalculatePoints_WithPositionOutOfRange_ReturnsInvalidPosition(int position)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(position, ThreeCountedPlayers, modeRules);

            Assert.Equal(FinalStandingsStatus.InvalidPosition, result.Status);
        }

        [Theory]
        [InlineData(NoCountedPlayers)]
        [InlineData(SevenCountedPlayers)]
        public void CalculatePoints_WithCountedPlayerCountOutOfRange_ReturnsInvalidCountedPlayerCount(
            int countedPlayerCount)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(FirstPosition, countedPlayerCount, modeRules);

            Assert.Equal(FinalStandingsStatus.InvalidCountedPlayerCount, result.Status);
        }

        [Fact]
        public void CalculatePoints_WithNullModeRulesAndValidArguments_ReturnsMissingModeRules()
        {
            MatchModeRules modeRules = null;

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(FirstPosition, ThreeCountedPlayers, modeRules);

            Assert.Equal(FinalStandingsStatus.MissingModeRules, result.Status);
        }

        [Fact]
        public void CalculatePoints_DefaultResult_IsNotCalculated()
        {
            (FinalStandingsStatus Status, int Points) result = default((FinalStandingsStatus Status, int Points));

            Assert.Equal(FinalStandingsStatus.NotCalculated, result.Status);
            Assert.NotEqual(FinalStandingsStatus.Calculated, result.Status);
        }

        [Fact]
        public void CalculatePoints_WithNullModeRules_ReturnsMissingModeRules()
        {
            MatchModeRules modeRules = null;

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(ZeroPosition, NoCountedPlayers, modeRules);

            Assert.Equal(FinalStandingsStatus.MissingModeRules, result.Status);
        }

        private static int CalculateModePoints(int cardsPerPlayerCount, int countedPlayerCount, int position)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));

            (FinalStandingsStatus Status, int Points) result =
                FinalStandings.CalculatePoints(position, countedPlayerCount, modeRules);
            Assert.Equal(FinalStandingsStatus.Calculated, result.Status);

            return result.Points;
        }

        private static MatchState CreateSixPlayerMatch()
        {
            return CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId,
                PlayerFId);
        }

        private static void WinChallenges(MatchState match, int playerId, int challengesToWin)
        {
            for (int attempt = 0; attempt < challengesToWin
                && GetPlayer(match, playerId).SuccessfulChallengeCount < challengesToWin; attempt++)
            {
                WinChallenge(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).SuccessfulChallengeCount >= challengesToWin,
                $"El jugador {playerId} no llegó a {challengesToWin} retos en la ronda {match.RoundNumber}.");
        }

        private static void AssertStandings(FinalStandings finalStandings, int[] expectedPlayerIds,
            int[] expectedPoints)
        {
            Assert.Equal(FinalStandingsStatus.Calculated, finalStandings.Status);
            Assert.Equal(expectedPlayerIds, finalStandings.Standings.Select(standing => standing.PlayerId));
            Assert.Equal(Enumerable.Range(FirstPosition, expectedPlayerIds.Length),
                finalStandings.Standings.Select(standing => standing.Position));
            Assert.Equal(expectedPoints, finalStandings.Standings.Select(standing => standing.Points));
        }

        private static MatchState CreateMatch(int cardsPerPlayerCount, params int[] playerIdsInOrder)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));
            Assert.True(MatchState.TryCreate(modeRules, playerIdsInOrder, out MatchState match));

            return match;
        }

        private static MatchPlayer GetPlayer(MatchState match, int playerId)
        {
            return match.Players.First(player => player.PlayerId == playerId);
        }

        private static void OpenAndConcede(MatchState match, int betValue)
        {
            int openingPlayerId = match.PlayerInTurn.PlayerId;
            BetActionStatus openStatus = match.OpenBet(openingPlayerId, betValue);
            Assert.True(openStatus == BetActionStatus.Accepted,
                $"El jugador {openingPlayerId} no pudo abrir la apuesta de {betValue} en la ronda "
                + $"{match.RoundNumber}: {openStatus}.");
            int maximumWithdrawals = match.Players.Count;

            for (int withdrawal = 0; withdrawal < maximumWithdrawals && match.Phase == RoundPhase.Betting;
                withdrawal++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                BetActionStatus status = match.WithdrawFromBet(blockingPlayerId);
                Assert.True(status == BetActionStatus.Accepted,
                    $"El jugador {blockingPlayerId} no pudo retirarse en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.Phase == RoundPhase.ChallengeReady,
                $"El reto no quedó listo en la ronda {match.RoundNumber}: fase {match.Phase}, turno de "
                + $"{match.PlayerInTurn.PlayerId}.");
        }

        private static void PlaceSafeCardsUntilTurnOf(MatchState match, int playerId)
        {
            int maximumPlacements = match.Players.Count;

            for (int placement = 0; placement < maximumPlacements && match.PlayerInTurn.PlayerId != playerId;
                placement++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                CardPlacementStatus status = match.PlaceCard(blockingPlayerId, SafeCard);
                Assert.True(status == CardPlacementStatus.Placed,
                    $"El jugador {blockingPlayerId} no pudo colocar en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.PlayerInTurn.PlayerId == playerId,
                $"El turno quedó en {match.PlayerInTurn.PlayerId} en la ronda {match.RoundNumber}, no en {playerId}.");
        }

        private static void BetOneOnOwnTopCard(MatchState match, int playerId, CardKind card)
        {
            PlaceSafeCardsUntilTurnOf(match, playerId);
            match.PlaceCard(playerId, card);
            PlaceSafeCardsUntilTurnOf(match, playerId);
            OpenAndConcede(match, OneCardBet);
            match.RevealCard(playerId, playerId, _nowUtc);
        }

        private static void WinChallenge(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, SafeCard);
        }

        private static void LoseCardOnOwnCat(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, FatalCatCard);
            int safeCardIndex = GetPlayer(match, playerId).HandCards.ToList().IndexOf(SafeCard);
            match.ChoosePunishmentCard(playerId, Math.Max(safeCardIndex, FirstCardIndex), _nowUtc);
        }

        private static void LoseCardsUntilLives(MatchState match, int playerId, int remainingLives)
        {
            int maximumLosses = match.ModeRules.CardsPerPlayerCount;

            for (int loss = 0; loss < maximumLosses && GetPlayer(match, playerId).Lives > remainingLives; loss++)
            {
                LoseCardOnOwnCat(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).Lives == remainingLives,
                $"El jugador {playerId} no quedó con {remainingLives} vidas en la ronda {match.RoundNumber}.");
        }

        private static void EliminateOnOwnCat(MatchState match, int playerId)
        {
            int maximumLosses = match.ModeRules.CardsPerPlayerCount;

            for (int loss = 0; loss < maximumLosses && !GetPlayer(match, playerId).IsEliminated; loss++)
            {
                LoseCardOnOwnCat(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).IsEliminated,
                $"El jugador {playerId} no quedó eliminado en la ronda {match.RoundNumber}.");
        }
    }
}
