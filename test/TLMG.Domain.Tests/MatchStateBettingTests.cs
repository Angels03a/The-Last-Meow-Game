using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStateBettingTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int EightCardsPerPlayer = 8;
        private const int FirstPlayerId = 1;
        private const int SecondPlayerId = 2;
        private const int ThirdPlayerId = 3;
        private const int FourthPlayerId = 4;
        private const int UnknownPlayerId = 99;
        private const int ThreePlayers = 3;
        private const int FourPlayers = 4;
        private const int PlacementsBeforeFatalCat = 4;
        private const int PlacementsForThreeCardsOnTable = 3;
        private const int PlacementsForEightCardsOnTable = 8;
        private const int TwoPlacementsBeforeThirdPlayer = 2;
        private const int ThreePlacementsUntilThirdPlayerAgain = 3;
        private const int TwoCardBet = 2;
        private const int ThreeCardBet = 3;
        private const int FourCardBet = 4;
        private const int FiveCardBet = 5;
        private const int FiveCardsOnTable = 5;
        private const int PlacementsForTwelveCardsOnTable = 12;

        [Fact]
        public void OpenBet_Scenario1Round1_ThirdPlayerOpensTwoWithFiveCardsOnTable()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsBeforeFatalCat);
            match.PlaceCard(SecondPlayerId, CardKind.FatalCat);

            BetActionStatus status = match.OpenBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.Equal(FiveCardsOnTable, match.CardsOnTable);
            Assert.Equal(RoundPhase.Betting, match.Phase);
            Assert.Equal(TwoCardBet, match.CurrentBet);
            Assert.Equal(ThirdPlayerId, match.BetLeader.PlayerId);
        }

        [Fact]
        public void WithdrawFromBet_Scenario1Round1_LeavesChallengeReadyForThirdPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsBeforeFatalCat);
            match.PlaceCard(SecondPlayerId, CardKind.FatalCat);
            match.OpenBet(ThirdPlayerId, TwoCardBet);

            match.WithdrawFromBet(FirstPlayerId);
            match.WithdrawFromBet(SecondPlayerId);

            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(ThirdPlayerId, match.BetLeader.PlayerId);
            Assert.Equal(TwoCardBet, match.CurrentBet);
            Assert.Equal(ThirdPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void OpenBet_Scenario2WithThreeCardsOnTable_LeavesChallengeReadyForThree()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.OpenBet(FirstPlayerId, ThreeCardBet);
            match.WithdrawFromBet(SecondPlayerId);
            match.WithdrawFromBet(ThirdPlayerId);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(FirstPlayerId, match.BetLeader.PlayerId);
            Assert.Equal(ThreeCardBet, match.CurrentBet);
        }

        [Fact]
        public void OpenBet_Scenario2WithValueAboveTable_ReturnsBetValueNotValid()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.OpenBet(FirstPlayerId, FourCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, status);
        }

        [Fact]
        public void RaiseBet_Scenario3WithRaiseAndWithdrawals_LeavesChallengeReadyForSecondPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, TwoCardBet);

            BetActionStatus raiseStatus = match.RaiseBet(SecondPlayerId, ThreeCardBet);
            match.WithdrawFromBet(ThirdPlayerId);
            match.WithdrawFromBet(FourthPlayerId);
            BetActionStatus withdrawStatus = match.WithdrawFromBet(FirstPlayerId);

            Assert.Equal(BetActionStatus.Accepted, raiseStatus);
            Assert.Equal(BetActionStatus.Accepted, withdrawStatus);
            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(SecondPlayerId, match.BetLeader.PlayerId);
            Assert.Equal(ThreeCardBet, match.CurrentBet);
        }

        [Fact]
        public void RaiseBet_Scenario3WithValueAboveCap_ReturnsBetValueNotValid()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, TwoCardBet);

            BetActionStatus status = match.RaiseBet(SecondPlayerId, FiveCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, status);
        }

        [Fact]
        public void RaiseBet_Scenario3WithValueEqualToCap_ReturnsAccepted()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, TwoCardBet);

            BetActionStatus status = match.RaiseBet(SecondPlayerId, FourCardBet);

            Assert.Equal(BetActionStatus.Accepted, status);
        }

        [Fact]
        public void OpenBet_WithEightCardMode_LimitsValueToCardsOnTable()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus aboveTableStatus = match.OpenBet(FirstPlayerId, FourCardBet);
            BetActionStatus tableStatus = match.OpenBet(FirstPlayerId, ThreeCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, aboveTableStatus);
            Assert.Equal(BetActionStatus.Accepted, tableStatus);
        }

        [Fact]
        public void OpenBet_WithValueAboveModeCap_ReturnsBetValueNotValid()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForTwelveCardsOnTable);

            BetActionStatus aboveCapStatus = match.OpenBet(FirstPlayerId, FiveCardBet);
            BetActionStatus capStatus = match.OpenBet(FirstPlayerId, FourCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, aboveCapStatus);
            Assert.Equal(BetActionStatus.Accepted, capStatus);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void OpenBet_WithZeroOrNegativeValue_ReturnsBetValueNotValid(int betValue)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.OpenBet(FirstPlayerId, betValue);

            Assert.Equal(BetActionStatus.BetValueNotValid, status);
        }

        [Fact]
        public void OpenBet_WithEmptyTable_ReturnsTableEmpty()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            BetActionStatus status = match.OpenBet(FirstPlayerId, 1);

            Assert.Equal(BetActionStatus.TableEmpty, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void OpenBet_WithEmptyHandAndValueOne_ReturnsAccepted()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);

            BetActionStatus status = match.OpenBet(FirstPlayerId, 1);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.Equal(1, match.CurrentBet);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(4)]
        public void OpenBet_WithEmptyHandAndValueAboveOne_ReturnsEmptyHandRequiresBetOfOne(int betValue)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);

            BetActionStatus status = match.OpenBet(FirstPlayerId, betValue);

            Assert.Equal(BetActionStatus.EmptyHandRequiresBetOfOne, status);
        }

        [Fact]
        public void RaiseBet_ByEmptyHandPlayer_ReturnsAccepted()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);
            match.OpenBet(FirstPlayerId, 1);

            BetActionStatus status = match.RaiseBet(SecondPlayerId, ThreeCardBet);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.Equal(ThreeCardBet, match.CurrentBet);
        }

        [Fact]
        public void WithdrawFromBet_ByEmptyHandPlayer_ReturnsAccepted()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);
            match.OpenBet(FirstPlayerId, 1);

            BetActionStatus status = match.WithdrawFromBet(SecondPlayerId);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.True(match.Players[1].HasWithdrawnFromBet);
        }

        [Fact]
        public void OpenBet_OutOfTurn_ReturnsNotPlayersTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.OpenBet(SecondPlayerId, 1);

            Assert.Equal(BetActionStatus.NotPlayersTurn, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void OpenBet_ByUnknownPlayer_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.OpenBet(UnknownPlayerId, 1);

            Assert.Equal(BetActionStatus.PlayerNotInMatch, status);
        }

        [Fact]
        public void OpenBet_WithBetInProgress_ReturnsBetInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);

            BetActionStatus status = match.OpenBet(SecondPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.BetInProgress, status);
        }

        [Fact]
        public void OpenBet_WithChallengeReady_ReturnsBetInProgress()
        {
            MatchState match = CreateReadyChallenge();

            BetActionStatus status = match.OpenBet(FirstPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.BetInProgress, status);
        }

        [Fact]
        public void RaiseBet_WithEqualValue_ReturnsBetValueNotValid()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsBeforeFatalCat);
            match.OpenBet(SecondPlayerId, TwoCardBet);

            BetActionStatus status = match.RaiseBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, status);
        }

        [Fact]
        public void RaiseBet_WithLowerValue_KeepsBetAndTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsBeforeFatalCat);
            match.OpenBet(SecondPlayerId, ThreeCardBet);

            BetActionStatus status = match.RaiseBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.BetValueNotValid, status);
            Assert.Equal(ThreeCardBet, match.CurrentBet);
            Assert.Equal(ThirdPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void RaiseBet_WithoutBet_ReturnsNoBetInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);

            BetActionStatus status = match.RaiseBet(FirstPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.NoBetInProgress, status);
        }

        [Fact]
        public void RaiseBet_WithChallengeReady_ReturnsNoBetInProgress()
        {
            MatchState match = CreateReadyChallenge();

            BetActionStatus status = match.RaiseBet(FirstPlayerId, ThreeCardBet);

            Assert.Equal(BetActionStatus.NoBetInProgress, status);
        }

        [Fact]
        public void RaiseBet_OutOfTurn_ReturnsNotPlayersTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);

            BetActionStatus status = match.RaiseBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.NotPlayersTurn, status);
        }

        [Fact]
        public void RaiseBet_ByWithdrawnPlayer_ReturnsNotPlayersTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);
            match.WithdrawFromBet(SecondPlayerId);

            BetActionStatus status = match.RaiseBet(SecondPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.NotPlayersTurn, status);
        }

        [Fact]
        public void WithdrawFromBet_WithBetInProgress_SkipsWithdrawnPlayerInNextTurns()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);
            match.WithdrawFromBet(SecondPlayerId);
            match.RaiseBet(ThirdPlayerId, TwoCardBet);
            match.RaiseBet(FourthPlayerId, ThreeCardBet);

            match.RaiseBet(FirstPlayerId, FourCardBet);

            Assert.Equal(ThirdPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void WithdrawFromBet_WithoutBet_ReturnsNoBetInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);

            BetActionStatus status = match.WithdrawFromBet(FirstPlayerId);

            Assert.Equal(BetActionStatus.NoBetInProgress, status);
            Assert.False(match.Players[0].HasWithdrawnFromBet);
        }

        [Fact]
        public void WithdrawFromBet_OutOfTurn_ReturnsNotPlayersTurn()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);

            BetActionStatus status = match.WithdrawFromBet(ThirdPlayerId);

            Assert.Equal(BetActionStatus.NotPlayersTurn, status);
        }

        [Fact]
        public void PlaceCard_WithBetInProgress_ReturnsBetInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);
            match.OpenBet(FirstPlayerId, 1);

            CardPlacementStatus status = match.PlaceCard(SecondPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.BetInProgress, status);
            Assert.Equal(PlacementsForThreeCardsOnTable, match.CardsOnTable);
        }

        [Fact]
        public void PlaceCard_WithChallengeReady_ReturnsBetInProgress()
        {
            MatchState match = CreateReadyChallenge();

            CardPlacementStatus status = match.PlaceCard(FirstPlayerId, CardKind.Safe);

            Assert.Equal(CardPlacementStatus.BetInProgress, status);
        }

        [Fact]
        public void RaiseBet_WithSuccessiveRaises_NeverGivesTurnToBetLeaderWhileOthersRemain()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            EmptyEveryHand(match);

            match.OpenBet(FirstPlayerId, 1);
            AssertPlayerInTurnIsNotBetLeader(match);
            match.RaiseBet(SecondPlayerId, TwoCardBet);
            AssertPlayerInTurnIsNotBetLeader(match);
            match.RaiseBet(ThirdPlayerId, ThreeCardBet);
            AssertPlayerInTurnIsNotBetLeader(match);
            match.RaiseBet(FirstPlayerId, FourCardBet);
            AssertPlayerInTurnIsNotBetLeader(match);
            match.WithdrawFromBet(SecondPlayerId);
            AssertPlayerInTurnIsNotBetLeader(match);
            match.WithdrawFromBet(ThirdPlayerId);

            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(FirstPlayerId, match.BetLeader.PlayerId);
            Assert.Equal(FourCardBet, match.CurrentBet);
        }

        [Fact]
        public void WithdrawFromBet_WhenOnlyOneBettorRemains_PutsTurnOnTheBettor()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, FourPlayers);
            PlaceSafeCards(match, PlacementsForEightCardsOnTable);
            match.OpenBet(FirstPlayerId, TwoCardBet);
            match.WithdrawFromBet(SecondPlayerId);
            match.WithdrawFromBet(ThirdPlayerId);

            match.WithdrawFromBet(FourthPlayerId);

            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(FirstPlayerId, match.PlayerInTurn.PlayerId);
            Assert.Equal(TwoCardBet, match.CurrentBet);
        }

        [Fact]
        public void OpenBet_WithoutOwnCardPlacedInRound_ReturnsNoCardPlacedInRound()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, TwoPlacementsBeforeThirdPlayer);

            BetActionStatus status = match.OpenBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.NoCardPlacedInRound, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Equal(ThirdPlayerId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void OpenBet_AfterPlacingOwnCard_ReturnsAccepted()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, TwoPlacementsBeforeThirdPlayer);
            match.OpenBet(ThirdPlayerId, TwoCardBet);
            PlaceSafeCards(match, ThreePlacementsUntilThirdPlayerAgain);

            BetActionStatus status = match.OpenBet(ThirdPlayerId, TwoCardBet);

            Assert.Equal(BetActionStatus.Accepted, status);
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

        private static MatchState CreateReadyChallenge()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, ThreePlayers);
            PlaceSafeCards(match, PlacementsForThreeCardsOnTable);
            match.OpenBet(FirstPlayerId, TwoCardBet);
            match.WithdrawFromBet(SecondPlayerId);
            match.WithdrawFromBet(ThirdPlayerId);

            return match;
        }

        private static void PlaceSafeCards(MatchState match, int placementCount)
        {
            for (int placementIndex = 0; placementIndex < placementCount; placementIndex++)
            {
                match.PlaceCard(match.PlayerInTurn.PlayerId, CardKind.Safe);
            }
        }

        private static void PlaceFatalCats(MatchState match, int placementCount)
        {
            for (int placementIndex = 0; placementIndex < placementCount; placementIndex++)
            {
                match.PlaceCard(match.PlayerInTurn.PlayerId, CardKind.FatalCat);
            }
        }

        private static void EmptyEveryHand(MatchState match)
        {
            int playerCount = match.Players.Count;

            PlaceSafeCards(match, match.ModeRules.SafeCardCount * playerCount);
            PlaceFatalCats(match, match.ModeRules.FatalCatCount * playerCount);
        }

        private static void AssertPlayerInTurnIsNotBetLeader(MatchState match)
        {
            Assert.NotSame(match.BetLeader, match.PlayerInTurn);
        }
    }
}
