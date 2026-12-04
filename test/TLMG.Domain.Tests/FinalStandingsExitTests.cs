using System;
using System.Linq;
using System.Collections.Generic;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    /// <summary>
    /// Tests final standings after exits (Rules 5.0.1, 5.0.2 and 5.0.4, Domain §4.3, H-11 and H-12). Players who left
    /// rank last by effective exit time, exit start and turn order. They receive 0 and are excluded from the base.
    /// </summary>
    public class FinalStandingsExitTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int PlayerDId = 4;
        private const int PlayerEId = 5;
        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int ThreeCardBet = 3;
        private const int FirstCardIndex = 0;
        private const int FirstPosition = 1;
        private const int NoChallenges = 0;
        private const int OneChallenge = 1;
        private const int GraceSeconds = 15;
        private const int FirstDisconnectionSeconds = 60;
        private const int SecondDisconnectionSeconds = 120;
        private const int LastExitSeconds = 300;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _firstDisconnectionUtc = _startUtc.AddSeconds(FirstDisconnectionSeconds);
        private static readonly DateTime _firstGraceEndUtc = _firstDisconnectionUtc.AddSeconds(GraceSeconds);
        private static readonly DateTime _secondDisconnectionUtc = _startUtc.AddSeconds(SecondDisconnectionSeconds);
        private static readonly int[] _noGuests = new int[0];
        private static readonly Func<int, int> _pickFirstCard = cardCount => FirstCardIndex;

        [Theory]
        [InlineData(false, 3)]
        [InlineData(true, 0)]
        public void CalculateFromMatch_WithCollectiveAbandonment_PreservesEliminatedPlayers(bool isGuest,
            int expectedFirstPoints)
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerCId);
            EliminateOnOwnCat(match, PlayerDId);
            var exits = new Dictionary<int, PlayerExit>
            {
                [PlayerBId] = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc),
                [PlayerAId] = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc)
            };

            PlayerExitStatus status = match.RemoveSimultaneousPlayers(exits, _pickFirstCard);
            FinalStandings result = FinalStandings.CalculateFromMatch(match, isGuest ? new[] { PlayerDId } : _noGuests);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.True(match.EndedByCollectiveAbandonment);
            Assert.Null(match.Winner);
            AssertStandings(result, new[] { PlayerDId, PlayerCId, PlayerAId, PlayerBId },
                new[] { expectedFirstPoints, 2, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_WhenAllPlayersAbandon_ReturnsZeroPoints()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            var exits = new[] { PlayerCId, PlayerBId, PlayerAId }.ToDictionary(id => id,
                id => CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc));

            match.RemoveSimultaneousPlayers(exits, _pickFirstCard);

            AssertStandings(FinalStandings.CalculateFromMatch(match, _noGuests),
                new[] { PlayerAId, PlayerBId, PlayerCId }, new[] { 0, 0, 0 });
        }

        [Fact]
        public void RemoveSimultaneousPlayers_WithOneSurvivor_DeclaresWinner()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            var exits = new[] { PlayerCId, PlayerBId }.ToDictionary(id => id,
                id => CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc));

            PlayerExitStatus status = match.RemoveSimultaneousPlayers(exits, _pickFirstCard);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.False(match.EndedByCollectiveAbandonment);
        }


        /// <summary>Checks CalculateFromMatch_ScenarioE61AfterBetLeaderLeft_PutsHimLastWithZero.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE61AfterBetLeaderLeft_PutsHimLastWithZero()
        {
            // Arrange: In E6-1, B leaves with the challenge ready. A then wins with two challenges.
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            match.OpenBet(PlayerAId, TwoCardBet);
            match.RaiseBet(PlayerBId, ThreeCardBet);
            match.WithdrawFromBet(PlayerCId);
            match.WithdrawFromBet(PlayerDId);
            match.WithdrawFromBet(PlayerAId);
            LeaveNow(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerDId, PlayerBId }, new[] { 3, 1, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE63AfterFirstPlayerLeft_PutsHimFourthWithZero.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE63AfterFirstPlayerLeft_PutsHimFourthWithZero()
        {
            // Arrange: In E6-3, everyone places a card, A leaves on their turn and B wins with two challenges.
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            LeaveNow(match, PlayerAId);
            WinChallenges(match, PlayerBId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerBId, PlayerCId, PlayerDId, PlayerAId }, new[] { 3, 1, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE64AfterTwoLeaves_Pays4And0And0.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE64AfterTwoLeaves_Pays4And0And0()
        {
            // Arrange: In six-card mode E6-4, B leaves, then C leaves. A wins with the minimum base of 2 and a +2
            // bonus.
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_startUtc), _pickFirstCard);
            match.PlaceCard(PlayerAId, SafeCard);
            match.RemovePlayer(PlayerCId, CreateVoluntaryExit(_firstDisconnectionUtc), _pickFirstCard);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 4, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE55WithTwoExits_RanksLaterExitHigher.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE55WithTwoExits_RanksLaterExitHigher()
        {
            // Arrange: In E5-5, D leaves voluntarily and E is removed when the grace period expires.
            PlayerExit exitOfD = CreateVoluntaryExit(_startUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);

            // Act
            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE55bSimultaneousDisconnections_RanksByTurnOrder.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE55bSimultaneousDisconnections_RanksByTurnOrder()
        {
            // Arrange: In E5-5b, D and E disconnect together. Both grace periods expire at 15 seconds.
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);

            // Act
            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 3, 1, 0, 0, 0 });
        }

        /// <summary>
        /// Checks CalculateFromMatch_ScenarioE55bDisconnectionsAtDifferentTimes_RanksLaterExitHigher.
        /// </summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE55bDisconnectionsAtDifferentTimes_RanksLaterExitHigher()
        {
            // Arrange: In this E5-5b variant, E disconnects later than D and E's grace period also ends later.
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_secondDisconnectionUtc,
                _secondDisconnectionUtc.AddSeconds(GraceSeconds));

            // Act
            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE55bVoluntaryExitAtGraceEnd_RanksAboveDisconnection.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE55bVoluntaryExitAtGraceEnd_RanksAboveDisconnection()
        {
            // Arrange: In E5-5b, D's grace period ends at the instant E leaves voluntarily.
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateVoluntaryExit(_firstGraceEndUtc);

            // Act
            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE55cEliminatedPlayerLeft_KeepsPositionAndPoints.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE55cEliminatedPlayerLeft_KeepsPositionAndPoints()
        {
            // Arrange: In six-card mode E5-5c, C is eliminated and leaves later. A wins and C counts toward the base.
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerCId);
            LeaveNow(match, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerDId, PlayerCId }, new[] { 5, 3, 2, 1 });
        }

        /// <summary>Checks CalculateFromMatch_ScenarioE56WithOneCountedPlayer_Pays5WithMinimumBase.</summary>
        [Fact]
        public void CalculateFromMatch_ScenarioE56WithOneCountedPlayer_Pays5WithMinimumBase()
        {
            // Arrange: In eight-card mode E5-6, B leaves, C is removed after the grace period and D leaves. A wins with
            // no challenges.
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_startUtc), _pickFirstCard);
            match.RemovePlayer(
                PlayerCId, CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc), _pickFirstCard);
            match.RemovePlayer(
                PlayerDId, CreateVoluntaryExit(_startUtc.AddSeconds(LastExitSeconds)), _pickFirstCard);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Equal(NoChallenges, match.Winner.SuccessfulChallengeCount);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerDId, PlayerCId, PlayerBId }, new[] { 5, 0, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_DomainScenario8WithOneLeaver_Pays5And3And2And1And0.</summary>
        [Fact]
        public void CalculateFromMatch_DomainScenario8WithOneLeaver_Pays5And3And2And1And0()
        {
            // Arrange: Domain scenario 8 has five players in six-card mode. P5 leaves midway and P1 wins.
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            WinChallenge(match, PlayerAId);
            LeaveNow(match, PlayerEId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 5, 3, 2, 1, 0 });
        }

        /// <summary>Checks CalculateFromMatch_GuestWhoLeft_IsNotCountedForBase.</summary>
        [Fact]
        public void CalculateFromMatch_GuestWhoLeft_IsNotCountedForBase()
        {
            // Arrange: Guest B leaves. Four players count toward a base of 3.
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            LeaveNow(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerBId });

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerDId, PlayerEId, PlayerBId },
                new[] { 4, 2, 1, 0, 0 });
        }

        /// <summary>Checks CalculateFromMatch_GuestWhoStays_IsCountedForBase.</summary>
        [Fact]
        public void CalculateFromMatch_GuestWhoStays_IsCountedForBase()
        {
            // Arrange: Guest C stays and E leaves. Four players including C count toward a base of 3.
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            LeaveNow(match, PlayerEId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            // Act
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerCId });

            // Assert
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 4, 2, 0, 0, 0 });
        }

        /// <summary>
        /// Five players in four-card mode. D leaves before E. B wins one challenge, A wins with two and C has none.
        /// </summary>
        private static FinalStandings FinishAfterExitsOfDAndE(PlayerExit exitOfD, PlayerExit exitOfE)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            match.RemovePlayer(PlayerDId, exitOfD, _pickFirstCard);
            match.RemovePlayer(PlayerEId, exitOfE, _pickFirstCard);
            WinChallenge(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);
            Assert.Equal(OneChallenge, GetPlayer(match, PlayerBId).SuccessfulChallengeCount);

            return FinalStandings.CalculateFromMatch(match, _noGuests);
        }

        /// <summary>Checks player order, consecutive ranks starting at 1 and points.</summary>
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

        /// <summary>The current player opens and all others fold, leaving the opener as the final bidder.</summary>
        private static void OpenAndConcede(MatchState match, int betValue)
        {
            match.OpenBet(match.PlayerInTurn.PlayerId, betValue);
            int maximumWithdrawals = match.Players.Count;

            for (int withdrawal = 0; withdrawal < maximumWithdrawals && match.Phase == RoundPhase.Betting;
                withdrawal++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                BetActionStatus status = match.WithdrawFromBet(blockingPlayerId);
                Assert.True(status == BetActionStatus.Accepted,
                    $"El jugador {blockingPlayerId} no pudo retirarse en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.Phase != RoundPhase.Betting,
                $"La apuesta no se cerró en la ronda {match.RoundNumber}; turno de {match.PlayerInTurn.PlayerId}.");
        }

        /// <summary>
        /// Players place a safe card in turn until the target player's turn. One full cycle is enough. A rejected
        /// placement or exhausted cycle reports the player and round that blocked progress.
        /// </summary>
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

        /// <summary>
        /// Others place safe cards until the player's turn. That player places the given card, waits another cycle and
        /// bids 1 on their own pile. A safe card wins and a Fatal Cat fails.
        /// </summary>
        private static void BetOneOnOwnTopCard(MatchState match, int playerId, CardKind card)
        {
            PlaceSafeCardsUntilTurnOf(match, playerId);
            match.PlaceCard(playerId, card);
            PlaceSafeCardsUntilTurnOf(match, playerId);
            OpenAndConcede(match, OneCardBet);
            match.RevealCard(playerId, playerId, _startUtc);
        }

        private static void WinChallenge(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, SafeCard);
        }

        private static void WinChallenges(MatchState match, int playerId, int challengeCount)
        {
            for (int attempt = 0; attempt < challengeCount
                && GetPlayer(match, playerId).SuccessfulChallengeCount < challengeCount; attempt++)
            {
                WinChallenge(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).SuccessfulChallengeCount >= challengeCount,
                $"El jugador {playerId} no llegó a {challengeCount} retos en la ronda {match.RoundNumber}.");
        }

        /// <summary>
        /// Fails on the player's own Fatal Cat and loses a safe card, or the first card if no safe card remains.
        /// </summary>
        private static void LoseCardOnOwnCat(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, FatalCatCard);
            int safeCardIndex = GetPlayer(match, playerId).HandCards.ToList().IndexOf(SafeCard);
            match.ChoosePunishmentCard(playerId, Math.Max(safeCardIndex, FirstCardIndex), _startUtc);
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

        private static PlayerExitStatus LeaveNow(MatchState match, int playerId)
        {
            return match.RemovePlayer(playerId, CreateVoluntaryExit(_startUtc), _pickFirstCard);
        }

        private static PlayerExit CreateVoluntaryExit(DateTime atUtc)
        {
            Assert.True(PlayerExit.TryCreateVoluntary(atUtc, out PlayerExit exit));
            return exit;
        }

        private static PlayerExit CreateDisconnectionExit(DateTime startedAtUtc, DateTime effectiveAtUtc)
        {
            Assert.True(PlayerExit.TryCreateDisconnection(startedAtUtc, effectiveAtUtc, out PlayerExit exit));
            return exit;
        }
    }
}
