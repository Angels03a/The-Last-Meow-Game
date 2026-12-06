using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchBettingTests
    {
        private const int MinimumPlayerCount = 3;
        private const int TwoCards = 2;
        private const int ThreeCards = 3;
        private const int OneCard = 1;
        private const int SecondRound = 2;
        private const int CardsPerPlayer = MatchPlayScenario.CardsPerPlayerCount;
        private const int OutOfRangeBet = 0;
        private const int FullLaps = CardsPerPlayer;

        [Fact]
        public void PlaceBet_ByThePlayerInTurnWithACardPlaced_OpensTheBetForEveryone()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int bettorUserId = scenario.UserIds[0];

            MatchDelivery delivery = scenario.PlaceBet(bettorUserId, TwoCards);

            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(MinimumPlayerCount, delivery.ViewDeliveries.Count);
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                MatchRoundPhase.Betting, viewDelivery.MatchView.Phase));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                TwoCards, viewDelivery.MatchView.CurrentBet));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                bettorUserId, viewDelivery.MatchView.BetLeaderUserId));
            int nextBettorUserId = scenario.UserIds[1];
            Assert.All(
                delivery.ViewDeliveries,
                viewDelivery => Assert.Equal(nextBettorUserId, viewDelivery.MatchView.PlayerInTurnUserId));
        }

        [Fact]
        public void PlaceBet_ByTheNextPlayerWithAHigherValue_RaisesTheBet()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            scenario.PlaceBet(scenario.UserIds[0], TwoCards);

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[1], ThreeCards);

            MatchView view = delivery.ViewDeliveries[0].MatchView;
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(ThreeCards, view.CurrentBet);
            Assert.Equal(scenario.UserIds[1], view.BetLeaderUserId);
            Assert.Equal(scenario.UserIds[2], view.PlayerInTurnUserId);
        }

        [Fact]
        public void WithdrawFromBet_ByEveryoneButTheBettor_LeavesTheChallengeReadyAndRecordsIt()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int bettorUserId = scenario.UserIds[0];
            scenario.PlaceBet(bettorUserId, TwoCards);
            scenario.Withdraw(scenario.UserIds[1]);

            MatchDelivery delivery = scenario.Withdraw(scenario.UserIds[2]);

            MatchView bettorView = delivery.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(bettorUserId))).MatchView;
            Assert.Equal(MatchRoundPhase.ChallengeReady, bettorView.Phase);
            Assert.True(bettorView.CanRevealCard);
            Assert.Equal(bettorUserId, bettorView.PlayerInTurnUserId);
            Assert.Equal(MatchChallengeStatus.InProgress, bettorView.Challenge.ChallengeStatus);
            Assert.Equal(bettorUserId, bettorView.Challenge.BettorUserId);
            Assert.Equal(TwoCards, bettorView.Challenge.PromisedCount);
            Assert.Empty(bettorView.Challenge.RevealedCards);
        }

        [Fact]
        public void WithdrawFromBet_WhileOthersStillBet_KeepsBettingAndMarksTheWithdrawal()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            scenario.PlaceBet(scenario.UserIds[0], OneCard);

            MatchDelivery delivery = scenario.Withdraw(scenario.UserIds[1]);

            MatchView view = delivery.ViewDeliveries[0].MatchView;
            Assert.Equal(MatchRoundPhase.Betting, view.Phase);
            Assert.Null(view.Challenge);
            Assert.True(view.Players.Single(player => player.UserId == scenario.UserIds[1]).HasWithdrawnFromBet);
            Assert.Equal(scenario.UserIds[2], view.PlayerInTurnUserId);
        }

        [Fact]
        public void PlaceBet_WithEmptyHand_AcceptsOnlyABetOfOne()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            PlaceAllCards(scenario);
            int bettorUserId = scenario.UserIds[0];

            MatchDelivery rejected = scenario.PlaceBet(bettorUserId, TwoCards);
            MatchDelivery accepted = scenario.PlaceBet(bettorUserId, OneCard);

            Assert.Equal(MatchErrorKeys.EmptyHandBet, rejected.ErrorKey);
            Assert.True(accepted.IsSuccess);
            Assert.Null(accepted.ErrorKey);
        }

        [Fact]
        public void PlaceBet_OutOfTurn_IsRejectedWithoutChangingTheVersion()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[0]);

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[1], OneCard);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.UserIds[0]));
        }

        [Fact]
        public void PlaceBet_WithoutAPlacedCard_IsRejectedWithNoCardPlaced()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.UserIds[0], MatchCardKind.Safe);

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[1], OneCard);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoCardPlaced, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceBet_OnAnEmptyTable_IsRejectedWithTableEmpty()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[0], OneCard);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.TableEmpty, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Theory]
        [InlineData(OutOfRangeBet)]
        [InlineData(-1)]
        [InlineData(CardsPerPlayer + 1)]
        public void PlaceBet_WithValueOutOfRange_IsRejectedWithBetValueNotValid(int betValue)
        {
            MatchPlayScenario scenario = StartWithOneCardEach();

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[0], betValue);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.BetValueNotValid, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceBet_RaisingWithoutExceedingTheCurrentBet_IsRejected()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            scenario.PlaceBet(scenario.UserIds[0], TwoCards);

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[1], TwoCards);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.BetValueNotValid, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void WithdrawFromBet_WithoutABetInProgress_IsRejectedWithNoBetInProgress()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();

            MatchDelivery delivery = scenario.Withdraw(scenario.UserIds[0]);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoBetInProgress, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_WhileTheBetIsOpen_IsRejectedWithBetInProgress()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            scenario.PlaceBet(scenario.UserIds[0], OneCard);

            MatchDelivery delivery = scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.BetInProgress, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceBet_WithoutSubscription_IsRejectedWithNotSubscribed()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchDelivery delivery = scenario.PlaceBet(scenario.UserIds[0], OneCard);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotSubscribed, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceBet_WithInvalidToken_IsRejectedWithInvalidSession()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();

            MatchDelivery delivery = scenario.Registry.PlaceBet(MatchPlayScenario.CallerWithToken("invalid"), OneCard);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceBet_AtTheMaximumOfTheViewRange_IsAcceptedAndOneMoreIsRejected()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int bettorUserId = scenario.UserIds[0];
            MatchView view = scenario.ReadViewAs(bettorUserId);

            MatchDelivery overTheMaximum = scenario.PlaceBet(bettorUserId, view.MaximumBetValue + 1);
            MatchDelivery atTheMaximum = scenario.PlaceBet(bettorUserId, view.MaximumBetValue);

            Assert.True(view.CanPlaceBet);
            Assert.Equal(MatchErrorKeys.BetValueNotValid, overTheMaximum.ErrorKey);
            Assert.True(atTheMaximum.IsSuccess);
            Assert.Null(atTheMaximum.ErrorKey);
        }

        [Fact]
        public void LeaveRoom_VoluntaryDuringABet_CancelsTheBetAndRestartsTheRound()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int bettorUserId = scenario.UserIds[0];
            scenario.PlaceBet(bettorUserId, TwoCards);
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[1]), out deliveries);

            MatchView bettorView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(bettorUserId))).MatchView;
            Assert.Equal(MatchRoundPhase.PlacingCards, bettorView.Phase);
            Assert.Equal(0, bettorView.CurrentBet);
            Assert.Equal(0, bettorView.BetLeaderUserId);
            Assert.Equal(SecondRound, bettorView.RoundNumber);
            Assert.Equal(0, bettorView.CardsOnTable);
            Assert.Equal(bettorUserId, bettorView.PlayerInTurnUserId);
            Assert.Null(bettorView.Challenge);
        }

        [Fact]
        public void LeaveRoom_VoluntaryByTheBettorWithTheChallengeReady_DropsTheChallenge()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            int bettorUserId = scenario.UserIds[0];
            scenario.PlaceBet(bettorUserId, TwoCards);
            scenario.Withdraw(scenario.UserIds[1]);
            scenario.Withdraw(scenario.UserIds[2]);
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(bettorUserId), out deliveries);

            Assert.All(deliveries, viewDelivery => Assert.Null(viewDelivery.MatchView.Challenge));
            Assert.All(deliveries, viewDelivery => Assert.Equal(
                MatchRoundPhase.PlacingCards, viewDelivery.MatchView.Phase));
            Assert.All(deliveries, viewDelivery => Assert.False(viewDelivery.MatchView.CanRevealCard));
        }

        private static MatchPlayScenario StartWithOneCardEach()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.PlaceOneSafeCardEach();

            return scenario;
        }

        private static void PlaceAllCards(MatchPlayScenario scenario)
        {
            for (int lapNumber = 0; lapNumber < FullLaps; lapNumber++)
            {
                MatchCardKind card = MatchCardKind.Safe;

                if (lapNumber == FullLaps - 1)
                {
                    card = MatchCardKind.FatalCat;
                }

                foreach (int userId in scenario.UserIds)
                {
                    scenario.Place(userId, card);
                }
            }
        }
    }
}
