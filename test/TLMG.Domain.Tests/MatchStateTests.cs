using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStateTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int EightCardsPerPlayer = 8;
        private const int FirstPlayerId = 1;
        private const int SecondPlayerId = 2;
        private const int ThirdPlayerId = 3;
        private const int UnknownPlayerId = 99;
        private const int ThreePlayers = 3;
        private const int SixPlayers = 6;
        private const CardKind UndefinedCardKind = (CardKind)99;
        private const int HandCardsAfterPlacement = 3;

        [Theory]
        [InlineData(4, 1, 3)]
        [InlineData(6, 1, 5)]
        [InlineData(8, 2, 6)]
        public void TryCreate_WithSupportedMode_DealsFatalCatsAndSafeCardsToEveryPlayer(
            int cardsPerPlayerCount,
            int expectedFatalCatCount,
            int expectedSafeCardCount)
        {
            MatchState match = CreateMatch(cardsPerPlayerCount, ThreePlayers);

            Assert.All(match.Players, player => Assert.Equal(
                expectedFatalCatCount, player.HandCards.Count(card => card == CardKind.FatalCat)));
            Assert.All(match.Players, player => Assert.Equal(
                expectedSafeCardCount, player.HandCards.Count(card => card == CardKind.Safe)));
        }

        [Theory]
        [InlineData(4)]
        [InlineData(6)]
        [InlineData(8)]
        public void TryCreate_WithSupportedMode_StartsWithLivesEqualToCardsPerPlayer(int cardsPerPlayerCount)
        {
            MatchState match = CreateMatch(cardsPerPlayerCount, ThreePlayers);

            Assert.All(match.Players, player => Assert.Equal(cardsPerPlayerCount, player.Lives));
        }

        [Fact]
        public void TryCreate_WithValidPlayers_StartsWithEmptyPileAndNoChallenges()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            Assert.All(match.Players, player => Assert.Empty(player.PileCards));
            Assert.All(match.Players, player => Assert.Equal(0, player.SuccessfulChallengeCount));
        }

        [Fact]
        public void TryCreate_WithValidPlayers_FreezesTurnOrderAsJoinOrder()
        {
            List<int> joinOrder = new List<int> { ThirdPlayerId, FirstPlayerId, SecondPlayerId };
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            Assert.True(MatchState.TryCreate(modeRules, joinOrder, out MatchState match));

            Assert.Equal(joinOrder, match.Players.Select(player => player.PlayerId));
        }

        [Fact]
        public void TryCreate_WithValidPlayers_StartsWithFirstPlayerActive()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(6)]
        public void TryCreate_WithBoundaryPlayerCount_CreatesMatch(int playerCount)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, playerCount);

            Assert.Equal(playerCount, match.Players.Count);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void TryCreate_WithTooFewPlayers_RejectsInput(int playerCount)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(FourCardsPerPlayer, out MatchModeRules rules));
            Assert.False(MatchState.TryCreate(
                rules,
                Enumerable.Range(FirstPlayerId, playerCount).ToArray(),
                out MatchState match));
            Assert.Null(match);
        }

        [Theory]
        [InlineData(7)]
        [InlineData(10)]
        public void TryCreate_WithTooManyPlayers_RejectsInput(int playerCount)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(FourCardsPerPlayer, out MatchModeRules rules));
            Assert.False(MatchState.TryCreate(
                rules,
                Enumerable.Range(FirstPlayerId, playerCount).ToArray(),
                out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void TryCreate_WithDuplicatePlayerIds_RejectsInput()
        {
            List<int> playerIds = new List<int> { FirstPlayerId, SecondPlayerId, FirstPlayerId };

            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(FourCardsPerPlayer, out MatchModeRules rules));
            Assert.False(MatchState.TryCreate(rules, playerIds, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void TryCreate_WithNullModeRules_RejectsInput()
        {
            Assert.False(MatchState.TryCreate(null, new List<int> { 1, 2, 3 }, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void TryCreate_WithNullPlayers_RejectsInput()
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(FourCardsPerPlayer, out MatchModeRules rules));
            Assert.False(MatchState.TryCreate(rules, null, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void PlaceCard_WithSafeCardOnTurn_ReturnsPlacedAndMovesCardToPile()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.Placed, status);
            Assert.Equal(HandCardsAfterPlacement, match.Players[0].HandCards.Count);
            Assert.Equal(new[] { CardKind.Safe }, match.Players[0].PileCards);
        }

        [Fact]
        public void PlaceCard_WithFatalCatOnTurn_LeavesCatOnTopOfPile()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.FatalCat);

            Assert.Equal(CardPlacementStatus.Placed, status);
            Assert.Equal(0, match.Players[0].HandCards.Count(card => card == CardKind.FatalCat));
            Assert.Equal(new[] { CardKind.FatalCat }, match.Players[0].PileCards);
        }

        [Theory]
        [InlineData(4)]
        [InlineData(6)]
        [InlineData(8)]
        public void PlaceCard_OnTurn_DoesNotChangeLives(int cardsPerPlayerCount)
        {
            MatchState match = CreateMatch(cardsPerPlayerCount, ThreePlayers);

            match.PlaceCard(FirstPlayerId, CardKind.Safe);

            Assert.Equal(cardsPerPlayerCount, match.Players[0].Lives);
        }

        [Fact]
        public void PlaceCard_OnTurn_PassesTurnToNextPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            match.PlaceCard(FirstPlayerId, CardKind.Safe);

            Assert.Equal(SecondPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void PlaceCard_ByLastPlayerOfOrder_PassesTurnToFirstPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            PlaceRound(match, CardKind.Safe);

            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void PlaceCard_WithSixPlayers_PassesTurnInJoinOrder()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, SixPlayers);

            PlaceRound(match, CardKind.Safe);

            Assert.All(match.Players, player => Assert.Single(player.PileCards));
            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void PlaceCard_WithSecondCard_KeepsLatestCardOnTop()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceRound(match, CardKind.Safe);

            match.PlaceCard(FirstPlayerId, CardKind.FatalCat);

            Assert.Equal(new[] { CardKind.Safe, CardKind.FatalCat }, match.Players[0].PileCards);
        }

        [Fact]
        public void PlaceCard_ByPlayerOutOfTurn_ReturnsNotPlayersTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            CardPlacementStatus status = match.PlaceCard(SecondPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.NotPlayersTurn, status);
        }

        [Fact]
        public void PlaceCard_ByPlayerOutOfTurn_KeepsStateUnchanged()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            match.PlaceCard(SecondPlayerId, CardKind.Safe);

            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
            Assert.Equal(FourCardsPerPlayer, match.Players[1].HandCards.Count);
            Assert.Empty(match.Players[1].PileCards);
        }

        [Fact]
        public void PlaceCard_ByUnknownPlayer_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            CardPlacementStatus status = match.PlaceCard(UnknownPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.PlayerNotInMatch, status);
        }

        [Fact]
        public void PlaceCard_WithEmptyHand_ReturnsHandEmpty()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.HandEmpty, status);
        }

        [Fact]
        public void PlaceCard_WithEmptyHand_KeepsLivesInThePile()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            EmptyEveryHand(match);

            Assert.Empty(match.Players[0].HandCards);
            Assert.Equal(FourCardsPerPlayer, match.Players[0].Lives);
        }

        [Fact]
        public void PlaceCard_WithFatalCatAlreadyPlaced_ReturnsCardNotInHand()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceRound(match, CardKind.FatalCat);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.FatalCat);

            Assert.Equal(CardPlacementStatus.CardNotInHand, status);
        }

        [Fact]
        public void PlaceCard_WithEightCards_PlacesBothFatalCats()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, ThreePlayers);

            PlaceRound(match, CardKind.FatalCat);
            PlaceRound(match, CardKind.FatalCat);

            Assert.Equal(new[] { CardKind.FatalCat, CardKind.FatalCat }, match.Players[0].PileCards);
        }

        [Fact]
        public void PlaceCard_WithEightCardsAndTwoCatsPlaced_ReturnsCardNotInHandForThird()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, ThreePlayers);
            PlaceRound(match, CardKind.FatalCat);
            PlaceRound(match, CardKind.FatalCat);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.FatalCat);

            Assert.Equal(CardPlacementStatus.CardNotInHand, status);
        }

        [Fact]
        public void PlaceCard_WithUndefinedCardKind_ReturnsCardNotInHand()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, UndefinedCardKind);

            Assert.Equal(CardPlacementStatus.CardNotInHand, status);
        }

        [Fact]
        public void PlaceCard_WhenCardIsNotInHand_KeepsTurnWithSamePlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            match.PlaceCard(FirstPlayerId, UndefinedCardKind);

            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
            Assert.Equal(FourCardsPerPlayer, match.Players[0].HandCards.Count);
        }

        [Fact]
        public void TryCreate_WithBothArgumentsNull_RejectsConfiguration()
        {
            Assert.False(MatchState.TryCreate(null, null, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void TryCreate_WithTooFewPlayersThatRepeat_RejectsConfiguration()
        {
            List<int> playerIds = new List<int> { FirstPlayerId, FirstPlayerId };
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            Assert.False(MatchState.TryCreate(modeRules, playerIds, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void TryCreate_WithDuplicatePlayerIds_RejectsConfiguration()
        {
            List<int> playerIds = new List<int> { FirstPlayerId, SecondPlayerId, FirstPlayerId };
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            Assert.False(MatchState.TryCreate(modeRules, playerIds, out MatchState match));
            Assert.Null(match);
        }

        [Fact]
        public void ModeRules_Always_HasNoPublicSetter()
        {
            PropertyInfo modeRulesProperty = typeof(MatchState).GetProperty(nameof(MatchState.ModeRules));

            MethodInfo publicSetter = modeRulesProperty.GetSetMethod(false);

            Assert.Null(publicSetter);
        }

        [Fact]
        public void PublicMethods_Always_DoNotAcceptModeRules()
        {
            MethodInfo[] publicMethods = typeof(MatchState).GetMethods(BindingFlags.Instance | BindingFlags.Public);

            IEnumerable<MethodInfo> methodsThatAcceptModeRules = publicMethods.Where(
                method => method.GetParameters().Any(parameter => parameter.ParameterType == typeof(MatchModeRules)));

            Assert.Empty(methodsThatAcceptModeRules);
        }

        private static MatchState CreateMatch(int cardsPerPlayerCount, int playerCount)
        {
            List<int> playerIds = Enumerable.Range(FirstPlayerId, playerCount).ToList();
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));
            Assert.True(MatchState.TryCreate(modeRules, playerIds, out MatchState match));

            return match;
        }

        private static void PlaceRound(MatchState match, CardKind card)
        {
            foreach (MatchPlayer player in match.Players.ToList())
            {
                match.PlaceCard(player.PlayerId, card);
            }
        }

        private static void EmptyEveryHand(MatchState match)
        {
            int safeCardCount = match.ModeRules.SafeCardCount;
            int fatalCatCount = match.ModeRules.FatalCatCount;

            for (int safeRoundIndex = 0; safeRoundIndex < safeCardCount; safeRoundIndex++)
            {
                PlaceRound(match, CardKind.Safe);
            }

            for (int fatalRoundIndex = 0; fatalRoundIndex < fatalCatCount; fatalRoundIndex++)
            {
                PlaceRound(match, CardKind.FatalCat);
            }
        }
    }
}
