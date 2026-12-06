using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchChallengeTests
    {
        private const int MinimumPlayerCount = 3;
        private const int PromisedTwoCards = 2;
        private const int SecondRound = 2;
        private const int CardsPerPlayer = MatchPlayScenario.CardsPerPlayerCount;
        private const int UnknownUserId = 99;
        private const int NoUserId = 0;

        [Fact]
        public void RevealCard_OwnPileWithABetOfOne_SucceedsAndStartsTheNextRound()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, 1);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchView view = delivery.ViewDeliveries[0].MatchView;
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(SecondRound, view.RoundNumber);
            Assert.Equal(MatchRoundPhase.PlacingCards, view.Phase);
            Assert.Equal(scenario.UserIds[0], view.PlayerInTurnUserId);
            Assert.Equal(1, view.Players.Single(player => player.UserId == scenario.UserIds[0])
                .SuccessfulChallengeCount);
            Assert.Equal(MatchChallengeStatus.Succeeded, view.Challenge.ChallengeStatus);
            Assert.Equal(CardsPerPlayer, view.Players.Single(player => player.UserId == scenario.UserIds[0])
                .HandCardCount);
        }

        [Fact]
        public void RevealCard_SecondSuccessfulChallenge_FinishesTheMatchWithTheWinner()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.WinRoundWithABetOfOne();
            scenario.ReachChallengeReady(MatchCardKind.Safe, 1);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            Assert.All(
                delivery.ViewDeliveries,
                viewDelivery => Assert.Equal(MatchRoundPhase.MatchFinished, viewDelivery.MatchView.Phase));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                scenario.UserIds[0], viewDelivery.MatchView.WinnerUserId));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                NoUserId, viewDelivery.MatchView.PlayerInTurnUserId));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                MatchChallengeStatus.Succeeded, viewDelivery.MatchView.Challenge.ChallengeStatus));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.False(viewDelivery.MatchView.CanPlaceCard));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                MinimumPlayerCount, viewDelivery.MatchView.FinalStandings.Count));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(scenario.UserIds[0],
                viewDelivery.MatchView.FinalStandings[0].UserId));
        }

        [Fact]
        public void RevealCard_PartialReveal_ShowsTheRevealedCardToEveryoneAndKeepsTheChallengeOpen()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.FatalCat, PromisedTwoCards);
            int bettorUserId = scenario.UserIds[0];

            MatchDelivery delivery = scenario.Reveal(bettorUserId, bettorUserId);

            MatchView otherView = delivery.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[2]))).MatchView;
            MatchPlayerView bettor = otherView.Players.Single(player => player.UserId == bettorUserId);
            MatchPlayerView second = otherView.Players.Single(player => player.UserId == scenario.UserIds[1]);
            Assert.Equal(new[] { MatchCardKind.Safe }, bettor.RevealedPileCards);
            Assert.Empty(second.RevealedPileCards);
            Assert.Equal(MatchChallengeStatus.InProgress, otherView.Challenge.ChallengeStatus);
            Assert.Single(otherView.Challenge.RevealedCards);
            Assert.Equal(MatchRoundPhase.ChallengeReady, otherView.Phase);
            Assert.True(delivery.ViewDeliveries[0].MatchView.CanRevealCard);
        }

        [Fact]
        public void RevealCard_OtherPileAfterTheOwnOne_CompletesThePromise()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, PromisedTwoCards);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[1]);

            MatchChallengeView challenge = delivery.ViewDeliveries[0].MatchView.Challenge;
            Assert.Equal(MatchChallengeStatus.Succeeded, challenge.ChallengeStatus);
            Assert.Equal(
                new[] { scenario.UserIds[0], scenario.UserIds[1] },
                challenge.RevealedCards.Select(card => card.PileOwnerUserId).ToArray());
        }

        [Fact]
        public void RevealCard_FatalCatOfAnotherPlayer_FailsAndOpensABlindPunishment()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.FatalCat, PromisedTwoCards);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[1]);

            Assert.NotNull(delivery);
            Assert.True(delivery.IsSuccess);
            Assert.Equal(MinimumPlayerCount, delivery.ViewDeliveries.Count);
            MatchViewDelivery recipient = delivery.ViewDeliveries.Single(
                entry => entry.Callback == scenario.CallbackOf(scenario.UserIds[2]));
            MatchView view = recipient.MatchView;
            Assert.NotNull(view);
            Assert.NotNull(view.Punishment);
            Assert.NotNull(view.Challenge);
            Assert.Equal(MatchRoundPhase.PunishmentPending, view.Phase);
            Assert.Equal(scenario.UserIds[1], view.Punishment.ChooserUserId);
            Assert.Equal(scenario.UserIds[0], view.Punishment.PunishedUserId);
            Assert.True(view.Punishment.IsBlindChoice);
            Assert.Equal(CardsPerPlayer, view.Punishment.CardSlotCount);
            Assert.Equal(MatchChallengeStatus.Failed, view.Challenge.ChallengeStatus);
            Assert.Equal(MatchPunishmentResolution.Pending, view.Challenge.PunishmentResolution);
            Assert.Equal(MatchCardKind.FatalCat, view.Challenge.RevealedCards.Last().Card);
            Assert.Equal(scenario.UserIds[1], view.Challenge.RevealedCards.Last().PileOwnerUserId);
        }

        [Fact]
        public void RevealCard_OwnFatalCat_FailsAndTheBettorChoosesSeeingHisHand()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachOwnPunishment();

            MatchView bettorView = scenario.ReadViewAs(scenario.UserIds[0]);
            Assert.False(bettorView.Punishment.IsBlindChoice);
            Assert.Equal(scenario.UserIds[0], bettorView.Punishment.ChooserUserId);
            Assert.True(bettorView.CanChoosePunishmentCard);
            Assert.Contains(MatchCardKind.FatalCat, bettorView.OwnHandCards);
        }

        [Fact]
        public void RevealCard_ByAPlayerWhoIsNotTheBettor_IsRejectedWithNotTheBettor()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, PromisedTwoCards);
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[0]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[1], scenario.UserIds[1]);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotTheBettor, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.UserIds[0]));
        }

        [Fact]
        public void RevealCard_AnotherPileBeforeTheOwnOne_IsRejectedWithOwnPileFirst()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, PromisedTwoCards);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[1]);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.OwnPileFirst, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void RevealCard_OnAPileWithNothingLeftToFlip_IsRejectedWithPileEmpty()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, PromisedTwoCards);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.PileEmpty, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void RevealCard_OnAPlayerWhoIsNotInTheMatch_IsRejectedWithPileOwnerNotInMatch()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.ReachChallengeReady(MatchCardKind.Safe, PromisedTwoCards);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], UnknownUserId);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.PileOwnerNotInMatch, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void RevealCard_WithoutAChallenge_IsRejectedWithNoChallenge()
        {
            MatchPlayScenario scenario = NewScenario();

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoChallenge, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_AfterASuccessfulChallenge_ClearsTheChallengeOutcome()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.WinRoundWithABetOfOne();

            MatchDelivery delivery = scenario.Place(scenario.UserIds[0], MatchCardKind.Safe);

            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Null(viewDelivery.MatchView.Challenge));
        }

        [Fact]
        public void SubscribeToMatch_AfterASuccessfulChallenge_StillShowsTheOutcomeUntilTheNextCard()
        {
            MatchPlayScenario scenario = NewScenario();
            scenario.WinRoundWithABetOfOne();

            MatchView view = scenario.ReadViewAs(scenario.UserIds[2]);

            Assert.Equal(MatchChallengeStatus.Succeeded, view.Challenge.ChallengeStatus);
            Assert.Equal(scenario.UserIds[0], view.Challenge.BettorUserId);
        }

        private static MatchPlayScenario NewScenario()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            return scenario;
        }
    }
}
