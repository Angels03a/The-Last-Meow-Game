using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchDeadlineTests
    {
        private const int MinimumPlayerCount = 3;
        private const int FatalCatIndexInBlindHand = 0;
        private const int FatalCatIndexInOwnHand = 3;
        private const int LivesAfterPunishment = MatchPlayScenario.CardsPerPlayerCount - 1;
        private const int SafeCardSlot = 0;
        private const int OneMillisecond = 1;

        private static readonly TimeSpan _punishmentLimit =
            TimeSpan.FromSeconds(ValidationRules.PunishmentChoiceSeconds);

        [Fact]
        public void SubscribeToMatch_JustBeforeTheLimit_KeepsThePunishmentPending()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[2]);
            scenario.Clock.Advance(_punishmentLimit - TimeSpan.FromMilliseconds(OneMillisecond));

            MatchView view = scenario.ReadViewAs(scenario.UserIds[2]);

            Assert.Equal(MatchRoundPhase.PunishmentPending, view.Phase);
            Assert.Equal(versionBefore, view.Version);
        }

        [Fact]
        public void SubscribeToMatch_AtTheLimitWithBlindPunishment_ResolvesAtRandomWithTheFatalCat()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[2]);
            scenario.RandomSource.Enqueue(FatalCatIndexInBlindHand);
            scenario.Clock.Advance(_punishmentLimit);

            MatchDelivery delivery = scenario.Subscribe(scenario.UserIds[2]);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.Equal(MinimumPlayerCount, delivery.ViewDeliveries.Count);
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                versionBefore + 1, viewDelivery.MatchView.Version));
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.DoesNotContain(MatchCardKind.FatalCat, punishedView.OwnHandCards);
            Assert.Equal(LivesAfterPunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(MatchRoundPhase.PlacingCards, punishedView.Phase);
        }

        [Fact]
        public void SubscribeToMatch_AtTheLimitWithOwnPunishment_ResolvesAtRandomWithTheFatalCat()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachOwnPunishment();
            scenario.RandomSource.Enqueue(FatalCatIndexInOwnHand);
            scenario.Clock.Advance(_punishmentLimit);

            MatchDelivery delivery = scenario.Subscribe(scenario.UserIds[2]);

            MatchView bettorView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.DoesNotContain(MatchCardKind.FatalCat, bettorView.OwnHandCards);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, bettorView.Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_AfterTheLimit_IsRejectedAfterApplyingTheRandomChoice()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            scenario.RandomSource.Enqueue(FatalCatIndexInBlindHand);
            scenario.Clock.Advance(_punishmentLimit + TimeSpan.FromMilliseconds(OneMillisecond));

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], SafeCardSlot);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoPunishmentPending, delivery.ErrorKey);
            Assert.Equal(MinimumPlayerCount, delivery.ViewDeliveries.Count);
            Assert.DoesNotContain(MatchCardKind.FatalCat, punishedView.OwnHandCards);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_JustBeforeTheLimit_IsAccepted()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            scenario.Clock.Advance(_punishmentLimit - TimeSpan.FromMilliseconds(OneMillisecond));

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], SafeCardSlot);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
        }

        [Fact]
        public void PlaceCard_AfterTheLimit_AppliesTheExpiryAndThenTheRequestedAction()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[2]);
            scenario.Clock.Advance(_punishmentLimit);

            MatchDelivery delivery = scenario.Place(scenario.UserIds[0], MatchCardKind.Safe);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(versionBefore + 1, punishedView.Version);
            Assert.Single(punishedView.OwnPileCards);
            Assert.Null(punishedView.Challenge);
        }

        [Fact]
        public void LeaveRoom_AfterTheLimit_AppliesTheExpiryBeforeTheExit()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            scenario.Clock.Advance(_punishmentLimit);
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[2]), out deliveries);

            MatchView chooserView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[1]))).MatchView;
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, chooserView.Challenge.PunishmentResolution);
            Assert.True(chooserView.Players.Single(player => player.UserId == scenario.UserIds[2]).HasLeftMatch);
        }

        [Fact]
        public void SubscribeToMatch_WithoutAPunishmentAfterALongTime_ChangesNothing()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[0]);
            scenario.Clock.Advance(_punishmentLimit + _punishmentLimit);

            int versionAfter = scenario.ReadVersionAs(scenario.UserIds[0]);

            Assert.Equal(versionBefore, versionAfter);
        }

        private static MatchPlayScenario StartBlindPunishment()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();

            return scenario;
        }

        private static MatchView ViewOf(MatchDelivery delivery, MatchPlayScenario scenario, int userId)
        {
            return delivery.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(userId))).MatchView;
        }
    }
}
