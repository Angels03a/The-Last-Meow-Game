using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchPunishmentTests
    {
        private const int MinimumPlayerCount = 3;
        private const int CardsPerPlayer = MatchPlayScenario.CardsPerPlayerCount;
        private const int LivesAfterOnePunishment = CardsPerPlayer - 1;
        private const int SecondRound = 2;
        private const int NoUserId = 0;
        private const int OutOfRangeSlot = CardsPerPlayer;
        private const int NegativeRandomIndex = -1;
        private const int FatalCatHandIndex = 0;
        private const int RoundsBeforeSingleLife = CardsPerPlayer - 1;
        private const int RemainingPlayerCount = MinimumPlayerCount - 1;
        private const int PunishedIndex = 0;
        private const int ChooserIndex = 1;
        private const int BystanderIndex = 2;
        private const int OneVersion = 1;
        private const int TwoVersions = 2;
        private const int GraceSeconds = 15;
        private const int ElapsedBeforeLossSeconds = 5;
        private const int ShortLinkConfirmationSeconds = 3;
        private const int LinkConfirmationSeconds = 7;
        private const int LossGapSeconds = 1;
        private const int OneSecond = 1;
        private const int OneMillisecond = 1;
        private const int NoPoints = 0;
        private const string ReturnChannelSuffix = "-return";
        private const int BlindPunishmentBet = 2;

        private static readonly TimeSpan _punishmentLimit =
            TimeSpan.FromSeconds(ValidationRules.PunishmentChoiceSeconds);
        private static readonly TimeSpan _elapsedBeforeLoss = TimeSpan.FromSeconds(ElapsedBeforeLossSeconds);
        private static readonly TimeSpan _remainingAtLoss = _punishmentLimit - _elapsedBeforeLoss;
        private static readonly TimeSpan _shortLinkConfirmation = TimeSpan.FromSeconds(ShortLinkConfirmationSeconds);
        private static readonly TimeSpan _linkConfirmation = TimeSpan.FromSeconds(LinkConfirmationSeconds);
        private static readonly TimeSpan _remainingAfterConfirmation = _punishmentLimit - _linkConfirmation;
        private static readonly TimeSpan _grace = TimeSpan.FromSeconds(GraceSeconds);
        private static readonly TimeSpan _lossGap = TimeSpan.FromSeconds(LossGapSeconds);
        private static readonly TimeSpan _oneSecond = TimeSpan.FromSeconds(OneSecond);
        private static readonly TimeSpan _oneMillisecond = TimeSpan.FromMilliseconds(OneMillisecond);

        [Fact]
        public void ChoosePunishmentCard_BlindWithAScrambledOrder_TranslatesTheSlotAndKeepsTheCat()
        {
            MatchPlayScenario scenario = StartBlindPunishment();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], 0);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.True(delivery.IsSuccess);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Contains(MatchCardKind.FatalCat, punishedView.OwnHandCards);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_BlindWithTheIdentityOrder_RemovesTheFatalCatAtSlotZero()
        {
            MatchPlayScenario scenario = StartBlindPunishment(3, 2, 1);

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], 0);

            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.DoesNotContain(MatchCardKind.FatalCat, punishedView.OwnHandCards);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
        }

        [Fact]
        public void ChoosePunishmentCard_Blind_AdvancesToTheNextRoundWithTheFirstActivePlayer()
        {
            MatchPlayScenario scenario = StartBlindPunishment();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], 0);

            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                SecondRound, viewDelivery.MatchView.RoundNumber));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                scenario.UserIds[0], viewDelivery.MatchView.PlayerInTurnUserId));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Null(viewDelivery.MatchView.Punishment));
        }

        [Fact]
        public void ChoosePunishmentCard_Blind_OthersSeeOnlyTheLivesGoingDown()
        {
            MatchPlayScenario scenario = StartBlindPunishment();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], 0);

            MatchView otherView = ViewOf(delivery, scenario, scenario.UserIds[2]);
            MatchPlayerView punished = otherView.Players.Single(player => player.UserId == scenario.UserIds[0]);
            Assert.Equal(LivesAfterOnePunishment, punished.HandCardCount);
            Assert.Equal(CardsPerPlayer, otherView.OwnHandCards.Count);
        }

        [Fact]
        public void ChoosePunishmentCard_OwnChoice_RemovesTheChosenHandCard()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachOwnPunishment();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[0], 0);

            MatchView bettorView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.True(delivery.IsSuccess);
            Assert.Contains(MatchCardKind.FatalCat, bettorView.OwnHandCards);
            Assert.Equal(LivesAfterOnePunishment, bettorView.OwnHandCards.Count);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, bettorView.Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_ByAPlayerWhoIsNotTheChooser_IsRejectedWithoutChanges()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[2]);

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[2], 0);

            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotTheChooser, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.UserIds[2]));
        }

        [Theory]
        [InlineData(NegativeRandomIndex)]
        [InlineData(OutOfRangeSlot)]
        public void ChoosePunishmentCard_BlindWithASlotOutOfRange_IsRejected(int slot)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[0];
            MatchView before = scenario.ReadViewAs(punishedUserId);

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], slot);

            MatchView after = scenario.ReadViewAs(punishedUserId);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.CardIndexNotValid, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(before.Version, after.Version);
            Assert.Equal(before.OwnHandCards.ToArray(), after.OwnHandCards.ToArray());
            Assert.Equal(before.Challenge.PunishmentResolution, after.Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_WithoutAPendingPunishment_IsRejected()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[0], 0);

            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoPunishmentPending, delivery.ErrorKey);
        }

        [Fact]
        public void PlaceCardAndPlaceBet_DuringAPunishment_AreRejectedWithPunishmentPending()
        {
            MatchPlayScenario scenario = StartBlindPunishment();

            MatchDelivery cardDelivery = scenario.Place(scenario.UserIds[0], MatchCardKind.Safe);
            MatchDelivery betDelivery = scenario.PlaceBet(scenario.UserIds[0], 1);

            Assert.False(cardDelivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.PunishmentPending, cardDelivery.ErrorKey);
            Assert.False(betDelivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.PunishmentPending, betDelivery.ErrorKey);
        }

        [Fact]
        public void RevealCard_FailingWithASingleLife_EliminatesWithoutAskingForAChoice()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            LoseSafeCardsToBlindPunishments(scenario);
            scenario.Place(scenario.UserIds[0], MatchCardKind.FatalCat);
            scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);
            scenario.Place(scenario.UserIds[2], MatchCardKind.Safe);
            scenario.PlaceBet(scenario.UserIds[0], 1);
            scenario.Withdraw(scenario.UserIds[1]);
            scenario.Withdraw(scenario.UserIds[2]);

            MatchDelivery delivery = scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            MatchView eliminatedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            MatchView otherView = ViewOf(delivery, scenario, scenario.UserIds[2]);
            Assert.Equal(MatchPunishmentResolution.SingleLifeNoChoice, otherView.Challenge.PunishmentResolution);
            Assert.True(otherView.Players.Single(player => player.UserId == scenario.UserIds[0]).IsEliminated);
            Assert.Null(otherView.Punishment);
            Assert.Equal(MatchRoundPhase.PlacingCards, otherView.Phase);
            Assert.Equal(scenario.UserIds[1], otherView.PlayerInTurnUserId);
            Assert.False(eliminatedView.CanPlaceCard);
            Assert.Empty(eliminatedView.OwnHandCards);
        }

        [Fact]
        public void LeaveRoom_WhenAnEliminatedPlayerLeaves_ChangesNothing()
        {
            MatchPlayScenario scenario = StartEliminationOfTheFirstPlayer();
            IReadOnlyList<MatchViewDelivery> deliveries;
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[1]);

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[0]), out deliveries);

            Assert.Empty(deliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.UserIds[1]));
        }

        [Fact]
        public void LeaveRoom_AfterAnEliminationWhenAnotherLeaves_TheLastActivePlayerWins()
        {
            MatchPlayScenario scenario = StartEliminationOfTheFirstPlayer();
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[1]), out deliveries);

            MatchView lastPlayerView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[2]))).MatchView;
            Assert.Equal(MatchRoundPhase.MatchFinished, lastPlayerView.Phase);
            Assert.Equal(scenario.UserIds[2], lastPlayerView.WinnerUserId);
        }

        [Fact]
        public void LeaveRoom_WhenThePunishedPlayerLeaves_CancelsThePunishmentAndRestartsTheRound()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[0]), out deliveries);

            MatchView chooserView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[1]))).MatchView;
            Assert.Null(chooserView.Punishment);
            Assert.False(chooserView.CanChoosePunishmentCard);
            Assert.Equal(MatchPunishmentResolution.Cancelled, chooserView.Challenge.PunishmentResolution);
            Assert.Equal(MatchRoundPhase.PlacingCards, chooserView.Phase);
            Assert.Equal(scenario.UserIds[1], chooserView.PlayerInTurnUserId);
        }

        [Fact]
        public void LeaveRoom_WhenTheChooserLeaves_ResolvesThePunishmentAtRandom()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            scenario.RandomSource.Enqueue(FatalCatHandIndex);
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[1]), out deliveries);

            MatchView punishedView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[0]))).MatchView;
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.DoesNotContain(MatchCardKind.FatalCat, punishedView.OwnHandCards);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Null(punishedView.Punishment);
        }

        [Fact]
        public void LeaveRoom_WhenAnUninvolvedPlayerLeaves_KeepsThePunishmentPending()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[2]), out deliveries);

            MatchView chooserView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(scenario.UserIds[1]))).MatchView;
            Assert.Equal(MatchRoundPhase.PunishmentPending, chooserView.Phase);
            Assert.True(chooserView.CanChoosePunishmentCard);
            Assert.Equal(MatchPunishmentResolution.Pending, chooserView.Challenge.PunishmentResolution);
            Assert.True(chooserView.Players.Single(player => player.UserId == scenario.UserIds[2]).HasLeftMatch);
        }

        [Fact]
        public void ChoosePunishmentCard_WhenAnUninvolvedPlayerIsDisconnected_IsRejectedWhileThePunishmentIsSuspended()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            DateTime startedAtUtc = scenario.Clock.NowUtc;
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            MatchView punishedBefore = scenario.ReadViewAs(punishedUserId);
            MatchView chooserBefore = scenario.ReadViewAs(chooserUserId);
            Assert.True(chooserBefore.CanChoosePunishmentCard);
            scenario.Clock.Advance(_elapsedBeforeLoss);
            IReadOnlyList<MatchViewDelivery> loss;
            bool wasRemoved = scenario.Registry.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + bystanderUserId, scenario.CallbackOf(bystanderUserId), out loss);
            Assert.True(wasRemoved);
            Assert.Equal(RemainingPlayerCount, loss.Count);
            Assert.All(loss, viewDelivery => AssertSuspendedPunishment(viewDelivery.MatchView, chooserBefore));
            int randomCallsBefore = scenario.RandomSource.CallCount;
            scenario.ConfirmMatchLinks(new[] { punishedUserId, chooserUserId }.Select(scenario.MatchCallerOf),
                _shortLinkConfirmation);
            MoveClockTo(scenario, startedAtUtc + _punishmentLimit + _oneSecond);

            MatchDelivery delivery = scenario.Choose(chooserUserId, FatalCatHandIndex);

            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.ReconnectionPending, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(randomCallsBefore, scenario.RandomSource.CallCount);
            MatchView chooserAfter = scenario.ReadViewAs(chooserUserId);
            MatchView punishedAfter = scenario.ReadViewAs(punishedUserId);
            AssertSuspendedPunishment(chooserAfter, chooserBefore);
            Assert.Equal(chooserBefore.Version + OneVersion, chooserAfter.Version);
            Assert.Equal(punishedBefore.OwnHandCards, punishedAfter.OwnHandCards);
            MatchDelivery recovery = scenario.Registry.SubscribeToMatch(CreateReturnCaller(scenario, bystanderUserId),
                scenario.MatchId, scenario.CallbackOf(bystanderUserId));
            Assert.True(recovery.IsSuccess);
            Assert.Null(recovery.ErrorKey);
            scenario.Clock.Advance(_remainingAtLoss - _oneMillisecond);
            MatchDelivery choice = scenario.Choose(chooserUserId, FatalCatHandIndex);
            Assert.True(choice.IsSuccess);
            Assert.Null(choice.ErrorKey);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser,
                ViewOf(choice, scenario, punishedUserId).Challenge.PunishmentResolution);
        }

        [Fact]
        public void PlaceCard_ByThePunishedPlayerWithAnUninvolvedOneDisconnected_IsRejectedWithReconnectionPending()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[2]));

            MatchDelivery attempt = scenario.Place(scenario.UserIds[0], MatchCardKind.Safe);

            Assert.False(attempt.IsSuccess);
            Assert.Equal("Match_ReconnectionPending", attempt.ErrorKey);
            Assert.Empty(attempt.ViewDeliveries);
        }

        [Theory]
        [InlineData(ChooserIndex)]
        [InlineData(BystanderIndex)]
        public void ChoosePunishmentCard_JustBeforeTheRemainingTimeAfterAReturn_IsAccepted(int disconnectedIndex)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            SessionChannelCaller chooserCaller = ReturnAfterTheOriginalLimit(scenario, disconnectedIndex);
            scenario.Clock.Advance(_remainingAtLoss - _oneMillisecond);

            MatchDelivery choice = scenario.Registry.ChoosePunishmentCard(chooserCaller, FatalCatHandIndex);

            Assert.True(choice.IsSuccess);
            Assert.Null(choice.ErrorKey);
            MatchView punishedView = ViewOf(choice, scenario, scenario.UserIds[PunishedIndex]);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(SecondRound, punishedView.RoundNumber);
        }

        [Theory]
        [InlineData(ChooserIndex)]
        [InlineData(BystanderIndex)]
        public void ChoosePunishmentCard_AtTheRemainingTimeAfterAReturn_IsRejectedAfterTheRandomChoice(
            int disconnectedIndex)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            SessionChannelCaller chooserCaller = ReturnAfterTheOriginalLimit(scenario, disconnectedIndex);
            scenario.RandomSource.Enqueue(FatalCatHandIndex);
            scenario.Clock.Advance(_remainingAtLoss);

            MatchDelivery choice = scenario.Registry.ChoosePunishmentCard(chooserCaller, FatalCatHandIndex);

            Assert.False(choice.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoPunishmentPending, choice.ErrorKey);
            Assert.Equal(MinimumPlayerCount, choice.ViewDeliveries.Count);
            MatchView punishedView = ViewOf(choice, scenario, scenario.UserIds[PunishedIndex]);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(SecondRound, punishedView.RoundNumber);
        }

        [Fact]
        public void SubscribeToMatch_AtTheChoosersGraceDeadline_AppliesTheExitAndOnlyThenTheRandomChoice()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            int versionBefore = scenario.ReadVersionAs(bystanderUserId);
            DateTime lostAtUtc = scenario.Clock.NowUtc;
            Assert.True(scenario.CloseMatchChannelOf(chooserUserId));
            int randomCallsBefore = scenario.RandomSource.CallCount;
            scenario.ConfirmMatchLinks(new[] { punishedUserId, bystanderUserId }.Select(scenario.MatchCallerOf),
                _linkConfirmation);
            MoveClockTo(scenario, lostAtUtc + _grace - _oneMillisecond);
            MatchView waiting = scenario.ReadViewAs(bystanderUserId);
            Assert.Equal(MatchRoundPhase.PunishmentPending, waiting.Phase);
            Assert.Equal(versionBefore + OneVersion, waiting.Version);
            Assert.Equal(randomCallsBefore, scenario.RandomSource.CallCount);
            scenario.RandomSource.Enqueue(FatalCatHandIndex);
            scenario.Clock.Advance(_oneMillisecond);

            MatchDelivery expiry = scenario.Subscribe(bystanderUserId);

            Assert.True(expiry.IsSuccess);
            Assert.Null(expiry.ErrorKey);
            Assert.Equal(RemainingPlayerCount, expiry.ViewDeliveries.Count);
            Assert.DoesNotContain(scenario.CallbackOf(chooserUserId), MatchPlayScenario.RecipientsOf(expiry));
            MatchView punishedView = ViewOf(expiry, scenario, punishedUserId);
            Assert.Equal(versionBefore + TwoVersions, punishedView.Version);
            Assert.Equal(SecondRound, punishedView.RoundNumber);
            Assert.Null(punishedView.Punishment);
            Assert.NotNull(punishedView.Challenge);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Empty(punishedView.ReconnectDeadlinesUtc);
            Assert.True(punishedView.Players.Single(player => player.UserId == chooserUserId).HasLeftMatch);
            Assert.False(punishedView.Players.Single(player => player.UserId == bystanderUserId).HasLeftMatch);
        }

        [Fact]
        public void ChoosePunishmentCard_AtTheBystandersGraceDeadline_AppliesTheExitAndResumesTheChoice()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            int versionBefore = scenario.ReadVersionAs(chooserUserId);
            DateTime lostAtUtc = scenario.Clock.NowUtc;
            Assert.True(scenario.CloseMatchChannelOf(bystanderUserId));
            scenario.ConfirmMatchLinks(new[] { punishedUserId, chooserUserId }.Select(scenario.MatchCallerOf),
                _linkConfirmation);
            MoveClockTo(scenario, lostAtUtc + _grace);

            MatchDelivery choice = scenario.Choose(chooserUserId, FatalCatHandIndex);

            Assert.True(choice.IsSuccess);
            Assert.Null(choice.ErrorKey);
            Assert.Equal(RemainingPlayerCount, choice.ViewDeliveries.Count);
            Assert.DoesNotContain(scenario.CallbackOf(bystanderUserId), MatchPlayScenario.RecipientsOf(choice));
            MatchView punishedView = ViewOf(choice, scenario, punishedUserId);
            Assert.Equal(versionBefore + TwoVersions, punishedView.Version);
            Assert.NotNull(punishedView.Challenge);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Empty(punishedView.ReconnectDeadlinesUtc);
            Assert.True(punishedView.Players.Single(player => player.UserId == bystanderUserId).HasLeftMatch);
            Assert.False(punishedView.Players.Single(player => player.UserId == chooserUserId).HasLeftMatch);
        }

        [Fact]
        public void ChoosePunishmentCard_AfterOverlappingLosses_ResumesOnlyWhenTheLastPlayerReturns()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            scenario.ConfirmMatchLinks(scenario.UserIds.Select(scenario.MatchCallerOf), _linkConfirmation);
            Assert.True(scenario.CloseMatchChannelOf(bystanderUserId));
            scenario.Clock.Advance(_lossGap);
            Assert.True(scenario.CloseMatchChannelOf(chooserUserId));
            scenario.Clock.Advance(_lossGap);

            MatchDelivery partial = scenario.Registry.SubscribeToMatch(CreateReturnCaller(scenario, bystanderUserId),
                scenario.MatchId, scenario.CallbackOf(bystanderUserId));
            int randomCallsBefore = scenario.RandomSource.CallCount;
            scenario.Clock.Advance(_remainingAfterConfirmation + _lossGap);
            SessionChannelCaller chooserCaller = CreateReturnCaller(scenario, chooserUserId);
            MatchDelivery release = scenario.Registry.SubscribeToMatch(
                chooserCaller, scenario.MatchId, scenario.CallbackOf(chooserUserId));
            scenario.Clock.Advance(_remainingAfterConfirmation - _oneMillisecond);
            MatchDelivery choice = scenario.Registry.ChoosePunishmentCard(chooserCaller, FatalCatHandIndex);

            Assert.True(partial.IsSuccess);
            Assert.Null(partial.ErrorKey);
            Assert.Equal(RemainingPlayerCount, partial.ViewDeliveries.Count);
            Assert.All(partial.ViewDeliveries, viewDelivery => Assert.Equal(
                MatchRoundPhase.PunishmentPending, viewDelivery.MatchView.Phase));
            Assert.All(partial.ViewDeliveries, viewDelivery => Assert.Equal(chooserUserId,
                Assert.Single(viewDelivery.MatchView.ReconnectDeadlinesUtc.Keys)));
            Assert.True(release.IsSuccess);
            Assert.Null(release.ErrorKey);
            Assert.Equal(MinimumPlayerCount, release.ViewDeliveries.Count);
            Assert.Equal(randomCallsBefore, scenario.RandomSource.CallCount);
            Assert.Equal(MatchRoundPhase.PunishmentPending, ViewOf(release, scenario, punishedUserId).Phase);
            Assert.True(ViewOf(release, scenario, chooserUserId).CanChoosePunishmentCard);
            Assert.True(choice.IsSuccess);
            Assert.Null(choice.ErrorKey);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser,
                ViewOf(choice, scenario, punishedUserId).Challenge.PunishmentResolution);
        }

        [Fact]
        public void ChoosePunishmentCard_AfterAnIndividualLossBecomesCollective_KeepsTheRemainingTimeOfTheFirstLoss()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int[] lossOrder = { scenario.UserIds[BystanderIndex], chooserUserId, punishedUserId };
            scenario.Clock.Advance(_elapsedBeforeLoss);
            foreach (int userId in lossOrder)
            {
                Assert.True(scenario.CloseMatchChannelOf(userId));
                scenario.Clock.Advance(_lossGap);
            }

            foreach (int userId in lossOrder.Where(userId => userId != punishedUserId))
            {
                Assert.True(scenario.Registry.SubscribeToMatch(
                    CreateReturnCaller(scenario, userId), scenario.MatchId, scenario.CallbackOf(userId)).IsSuccess);
            }

            MatchDelivery release = scenario.Registry.SubscribeToMatch(CreateReturnCaller(scenario, punishedUserId),
                scenario.MatchId, scenario.CallbackOf(punishedUserId));
            scenario.Clock.Advance(_remainingAtLoss - _oneMillisecond);
            MatchDelivery choice = scenario.Registry.ChoosePunishmentCard(
                CreateReturnCaller(scenario, chooserUserId), FatalCatHandIndex);

            Assert.True(release.IsSuccess);
            Assert.Null(release.ErrorKey);
            Assert.Equal(MinimumPlayerCount, release.ViewDeliveries.Count);
            Assert.All(release.ViewDeliveries, viewDelivery => Assert.Empty(
                viewDelivery.MatchView.ReconnectDeadlinesUtc));
            Assert.True(ViewOf(release, scenario, chooserUserId).CanChoosePunishmentCard);
            Assert.True(choice.IsSuccess);
            Assert.Null(choice.ErrorKey);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser,
                ViewOf(choice, scenario, punishedUserId).Challenge.PunishmentResolution);
        }

        [Theory]
        [InlineData(ChooserIndex, PunishedIndex, MatchPunishmentResolution.ChosenAtRandom)]
        [InlineData(PunishedIndex, ChooserIndex, MatchPunishmentResolution.Cancelled)]
        public void LeaveRoom_DuringThePause_AppliesTheExitRulesAndRestoresOnlyAValidPunishment(
            int leavingIndex, int remainingIndex, MatchPunishmentResolution expectedResolution)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int leavingUserId = scenario.UserIds[leavingIndex];
            int remainingUserId = scenario.UserIds[remainingIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            scenario.Clock.Advance(_elapsedBeforeLoss);
            Assert.True(scenario.CloseMatchChannelOf(bystanderUserId));
            int randomCallsBefore = scenario.RandomSource.CallCount;

            IReadOnlyList<MatchViewDelivery> departure;
            LobbyMembershipChange change = scenario.Registry.LeaveRoom(scenario.TokenOf(leavingUserId), out departure);
            int randomCallsAfterExit = scenario.RandomSource.CallCount;
            MatchDelivery recovery = scenario.Registry.SubscribeToMatch(CreateReturnCaller(scenario, bystanderUserId),
                scenario.MatchId, scenario.CallbackOf(bystanderUserId));

            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            MatchViewDelivery remainingDelivery = Assert.Single(departure);
            Assert.Same(scenario.CallbackOf(remainingUserId), remainingDelivery.Callback);
            Assert.NotNull(remainingDelivery.MatchView);
            Assert.True(remainingDelivery.MatchView.Players.Single(player => player.UserId == leavingUserId)
                .HasLeftMatch);
            Assert.False(remainingDelivery.MatchView.CanChoosePunishmentCard);
            Assert.Equal(randomCallsBefore, randomCallsAfterExit);
            Assert.True(recovery.IsSuccess);
            Assert.Null(recovery.ErrorKey);
            Assert.Equal(RemainingPlayerCount, recovery.ViewDeliveries.Count);
            MatchView restored = ViewOf(recovery, scenario, remainingUserId);
            Assert.Null(restored.Punishment);
            Assert.NotEqual(MatchRoundPhase.PunishmentPending, restored.Phase);
            Assert.Equal(SecondRound, restored.RoundNumber);
            Assert.NotNull(restored.Challenge);
            Assert.Equal(expectedResolution, restored.Challenge.PunishmentResolution);
            Assert.Empty(restored.ReconnectDeadlinesUtc);
        }

        [Fact]
        public void RemoveMatchChannel_AfterThePunishmentLimit_ResolvesTheExpiredChoiceWithoutSuspendingIt()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            DateTime startedAtUtc = scenario.Clock.NowUtc;
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            int versionBefore = scenario.ReadVersionAs(punishedUserId);
            scenario.ConfirmMatchLinks(scenario.UserIds.Select(scenario.MatchCallerOf), _linkConfirmation);
            scenario.RandomSource.Enqueue(FatalCatHandIndex);
            MoveClockTo(scenario, startedAtUtc + _punishmentLimit);

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(MatchPlayScenario.MatchChannelPrefix
                + bystanderUserId, scenario.CallbackOf(bystanderUserId), out IReadOnlyList<MatchViewDelivery> loss);

            Assert.True(wasRemoved);
            Assert.Equal(RemainingPlayerCount, loss.Count);
            MatchViewDelivery punishedDelivery = Assert.Single(loss,
                viewDelivery => viewDelivery.Callback == scenario.CallbackOf(punishedUserId));
            MatchView punishedView = punishedDelivery.MatchView;
            Assert.NotNull(punishedView);
            Assert.Equal(versionBefore + OneVersion, punishedView.Version);
            Assert.Equal(SecondRound, punishedView.RoundNumber);
            Assert.Equal(MatchRoundPhase.PlacingCards, punishedView.Phase);
            Assert.Null(punishedView.Punishment);
            Assert.NotNull(punishedView.Challenge);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(bystanderUserId, Assert.Single(punishedView.ReconnectDeadlinesUtc.Keys));
        }

        [Fact]
        public void PlaceCard_WhenTheRestoredPunishmentDeadlineIsOutOfRange_CancelsTheMatchOnce()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int bystanderUserId = scenario.UserIds[BystanderIndex];
            scenario.Clock.Advance(_elapsedBeforeLoss);
            DateTime lostAtUtc = scenario.Clock.NowUtc;
            Assert.True(scenario.CloseMatchChannelOf(bystanderUserId));
            MoveClockTo(scenario, DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc));
            Logger logger = (Logger)LogManager.GetLogger(
                typeof(SessionRegistry).Assembly, typeof(SessionRegistry)).Logger;
            MemoryAppender events = new MemoryAppender();
            Level previousLevel = logger.Level;
            bool wasConfigured = logger.Repository.Configured;
            MatchDelivery attempt;
            MatchDelivery repeated;
            LoggingEvent[] diagnostics;
            try
            {
                logger.AddAppender(events);
                logger.Level = Level.Error;
                logger.Repository.Configured = true;
                attempt = scenario.Place(punishedUserId, MatchCardKind.Safe);
                repeated = scenario.Place(punishedUserId, MatchCardKind.Safe);
                diagnostics = events.GetEvents();
            }
            finally
            {
                logger.RemoveAppender(events);
                logger.Level = previousLevel;
                logger.Repository.Configured = wasConfigured;
                events.Close();
            }

            Assert.False(attempt.IsSuccess);
            Assert.Equal(MatchErrorKeys.MatchFinished, attempt.ErrorKey);
            Assert.False(repeated.IsSuccess);
            Assert.Equal(MatchErrorKeys.MatchFinished, repeated.ErrorKey);
            LoggingEvent diagnostic = Assert.Single(diagnostics);
            Assert.Equal(Level.Error, diagnostic.Level);
            Assert.Contains(scenario.MatchId.ToString(), diagnostic.RenderedMessage);
            Assert.Contains(PunishmentStatus.DeadlineOutOfRange.ToString(), diagnostic.RenderedMessage);
            GameFinalization finalization = Assert.Single(scenario.History.Finalizations);
            Assert.Equal(scenario.MatchId, finalization.MatchId);
            Assert.True(finalization.IsAbandoned);
            Assert.Equal(scenario.UserIds.OrderBy(userId => userId),
                finalization.Participants.Select(record => record.UserId).OrderBy(userId => userId));
            Assert.All(finalization.Participants, record => Assert.NotEqual(
                GameParticipantFinalStatus.Winner, record.FinalStatus));
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(NoPoints, record.Points));
            GameParticipantRecord expired = FindRecordOf(finalization, bystanderUserId);
            Assert.Equal(GameParticipantFinalStatus.Kicked, expired.FinalStatus);
            Assert.Equal(lostAtUtc + _grace, expired.LeftAtUtc);
            foreach (int userId in new[] { punishedUserId, chooserUserId })
            {
                GameParticipantRecord remaining = FindRecordOf(finalization, userId);
                Assert.Equal(GameParticipantFinalStatus.Unclassified, remaining.FinalStatus);
                Assert.Null(remaining.LeftAtUtc);
            }
        }

        [Theory]
        [InlineData(NegativeRandomIndex)]
        [InlineData(OutOfRangeSlot)]
        public void LeaveRoom_WithInvalidRandomIndex_UsesFallbackAndCompletesExit(int invalidIndex)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[0];
            int chooserUserId = scenario.UserIds[1];
            scenario.RandomSource.UncheckedNextIndex = invalidIndex;
            IReadOnlyList<MatchViewDelivery> deliveries;

            scenario.Registry.LeaveRoom(scenario.TokenOf(chooserUserId), out deliveries);

            MatchView punishedView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(punishedUserId))).MatchView;
            Assert.True(punishedView.Players.Single(player => player.UserId == chooserUserId).HasLeftMatch);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Null(punishedView.Punishment);
            Assert.False(scenario.RandomSource.UncheckedNextIndex.HasValue);
        }

        [Theory]
        [InlineData(NegativeRandomIndex)]
        [InlineData(OutOfRangeSlot)]
        public void ExpirePunishment_WithInvalidRandomIndex_UsesFallbackAndRemovesOneCard(int invalidIndex)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[0];
            scenario.RandomSource.UncheckedNextIndex = invalidIndex;
            scenario.Clock.Advance(TimeSpan.FromSeconds(ValidationRules.PunishmentChoiceSeconds));

            MatchDelivery delivery = scenario.Subscribe(punishedUserId);

            Assert.True(delivery.IsSuccess);
            MatchView punishedView = ViewOf(delivery, scenario, punishedUserId);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(SecondRound, punishedView.RoundNumber);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Null(punishedView.Punishment);
            Assert.False(scenario.RandomSource.UncheckedNextIndex.HasValue);
        }

        [Theory]
        [InlineData(NegativeRandomIndex)]
        [InlineData(OutOfRangeSlot)]
        public void ResumePunishment_WithInvalidRandomIndex_UsesFallbackAndCompletesRecovery(int invalidIndex)
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[0];
            int chooserUserId = scenario.UserIds[1];
            Assert.True(scenario.CloseMatchChannelOf(punishedUserId));
            IReadOnlyList<MatchViewDelivery> deliveries;
            scenario.Registry.LeaveRoom(scenario.TokenOf(chooserUserId), out deliveries);
            scenario.RandomSource.UncheckedNextIndex = invalidIndex;

            MatchDelivery delivery = scenario.Subscribe(punishedUserId);

            Assert.True(delivery.IsSuccess);
            MatchView punishedView = ViewOf(delivery, scenario, punishedUserId);
            Assert.True(punishedView.Players.Single(player => player.UserId == chooserUserId).HasLeftMatch);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, punishedView.Challenge.PunishmentResolution);
            Assert.Null(punishedView.Punishment);
            Assert.False(scenario.RandomSource.UncheckedNextIndex.HasValue);
        }

        [Theory]
        [InlineData(NegativeRandomIndex)]
        [InlineData(OutOfRangeSlot)]
        public void ChoosePunishmentCard_WithInvalidShuffleIndex_UsesFallbackAndKeepsValidSlots(int invalidIndex)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.RandomSource.UncheckedNextIndex = invalidIndex;
            scenario.ReachBlindPunishment();

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[1], FatalCatHandIndex);

            Assert.True(delivery.IsSuccess);
            MatchView punishedView = ViewOf(delivery, scenario, scenario.UserIds[0]);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
            Assert.Null(punishedView.Punishment);
            Assert.False(scenario.RandomSource.UncheckedNextIndex.HasValue);
        }

        private static MatchPlayScenario StartBlindPunishment(params int[] shuffleIndexes)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachChallengeReady(MatchCardKind.FatalCat, BlindPunishmentBet);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            foreach (int shuffleIndex in shuffleIndexes)
            {
                scenario.RandomSource.Enqueue(shuffleIndex);
            }

            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[1]);

            return scenario;
        }

        private static void LoseSafeCardsToBlindPunishments(MatchPlayScenario scenario)
        {
            for (int roundNumber = 0; roundNumber < RoundsBeforeSingleLife; roundNumber++)
            {
                scenario.ReachChallengeReady(MatchCardKind.FatalCat, BlindPunishmentBet);
                scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);
                scenario.Reveal(scenario.UserIds[0], scenario.UserIds[1]);
                scenario.Choose(scenario.UserIds[1], 0);
            }
        }

        [Fact]
        public void GetRecoveryContext_EliminatedPlayerCanReturnAsSpectatorAfterLogin()
        {
            MatchPlayScenario scenario = StartEliminationOfTheFirstPlayer();
            int userId = scenario.CreatorUserId;
            Assert.True(scenario.CloseMatchChannelOf(userId));
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Spectator"),
                out string replacement, out _));
            SessionRecovery context = scenario.Registry.GetRecoveryContext(replacement).OperationResult;

            Assert.Equal(scenario.MatchId, context.MatchId);
            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(replacement, "spectator"),
                context.MatchId.Value, new MatchCallbackStub());
            MatchView view = Assert.Single(delivery.ViewDeliveries).MatchView;
            Assert.True(view.Players.Single(player => player.UserId == userId).IsEliminated);
            Assert.Empty(view.OwnHandCards);
            Assert.Empty(view.OwnPileCards);
            Assert.False(view.CanPlaceCard);
        }

        private static MatchPlayScenario StartEliminationOfTheFirstPlayer()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            LoseSafeCardsToBlindPunishments(scenario);
            scenario.Place(scenario.UserIds[0], MatchCardKind.FatalCat);
            scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);
            scenario.Place(scenario.UserIds[2], MatchCardKind.Safe);
            scenario.PlaceBet(scenario.UserIds[0], 1);
            scenario.Withdraw(scenario.UserIds[1]);
            scenario.Withdraw(scenario.UserIds[2]);
            scenario.Reveal(scenario.UserIds[0], scenario.UserIds[0]);

            return scenario;
        }

        private static MatchView ViewOf(MatchDelivery delivery, MatchPlayScenario scenario, int userId)
        {
            Assert.NotNull(delivery);
            Assert.NotNull(delivery.ViewDeliveries);
            MatchViewDelivery viewDelivery = Assert.Single(delivery.ViewDeliveries, entry => ReferenceEquals(
                entry.Callback, scenario.CallbackOf(userId)));
            Assert.NotNull(viewDelivery.MatchView);

            return viewDelivery.MatchView;
        }

        private static SessionChannelCaller CreateReturnCaller(MatchPlayScenario scenario, int userId)
        {
            string channelId = MatchPlayScenario.MatchChannelPrefix + userId + ReturnChannelSuffix;

            return new SessionChannelCaller(scenario.TokenOf(userId), channelId);
        }

        private static void MoveClockTo(MatchPlayScenario scenario, DateTime targetUtc)
        {
            scenario.Clock.Advance(targetUtc - scenario.Clock.NowUtc);
        }

        private static GameParticipantRecord FindRecordOf(GameFinalization finalization, int userId)
        {
            return finalization.Participants.Single(record => record.UserId == userId);
        }

        private static SessionChannelCaller ReturnAfterTheOriginalLimit(MatchPlayScenario scenario,
            int disconnectedIndex)
        {
            DateTime startedAtUtc = scenario.Clock.NowUtc;
            int punishedUserId = scenario.UserIds[PunishedIndex];
            int chooserUserId = scenario.UserIds[ChooserIndex];
            int disconnectedUserId = scenario.UserIds[disconnectedIndex];
            int versionBefore = scenario.ReadVersionAs(punishedUserId);
            scenario.Clock.Advance(_elapsedBeforeLoss);
            Assert.True(scenario.CloseMatchChannelOf(disconnectedUserId));
            scenario.ConfirmMatchLinks(scenario.UserIds.Where(userId => userId != disconnectedUserId)
                .Select(scenario.MatchCallerOf), _shortLinkConfirmation);
            MoveClockTo(scenario, startedAtUtc + _punishmentLimit + _oneSecond);
            SessionChannelCaller returnCaller = CreateReturnCaller(scenario, disconnectedUserId);

            MatchDelivery recovery = scenario.Registry.SubscribeToMatch(
                returnCaller, scenario.MatchId, scenario.CallbackOf(disconnectedUserId));

            Assert.True(recovery.IsSuccess);
            Assert.Null(recovery.ErrorKey);
            Assert.Equal(MinimumPlayerCount, recovery.ViewDeliveries.Count);
            Assert.All(recovery.ViewDeliveries, viewDelivery => Assert.Equal(
                versionBefore + TwoVersions, viewDelivery.MatchView.Version));
            Assert.All(recovery.ViewDeliveries, viewDelivery => Assert.Equal(
                MatchRoundPhase.PunishmentPending, viewDelivery.MatchView.Phase));
            Assert.All(recovery.ViewDeliveries, viewDelivery => Assert.Empty(
                viewDelivery.MatchView.ReconnectDeadlinesUtc));
            Assert.True(ViewOf(recovery, scenario, chooserUserId).CanChoosePunishmentCard);
            SessionChannelCaller chooserCaller = scenario.MatchCallerOf(chooserUserId);
            if (disconnectedUserId == chooserUserId)
            {
                chooserCaller = returnCaller;
            }

            return chooserCaller;
        }

        private static void AssertSuspendedPunishment(MatchView view, MatchView before)
        {
            Assert.NotNull(before);
            Assert.NotNull(before.Punishment);
            Assert.NotNull(view);
            Assert.NotNull(view.Punishment);
            Assert.NotNull(view.Challenge);
            Assert.Equal(MatchRoundPhase.PunishmentPending, view.Phase);
            Assert.Equal(before.RoundNumber, view.RoundNumber);
            Assert.Equal(before.PlayerInTurnUserId, view.PlayerInTurnUserId);
            Assert.Equal(before.Punishment.PunishedUserId, view.Punishment.PunishedUserId);
            Assert.Equal(before.Punishment.ChooserUserId, view.Punishment.ChooserUserId);
            Assert.Equal(before.Punishment.CardSlotCount, view.Punishment.CardSlotCount);
            Assert.Equal(MatchPunishmentResolution.Pending, view.Challenge.PunishmentResolution);
            Assert.False(view.CanChoosePunishmentCard);
            Assert.Equal(before.Players.Select(player => (player.UserId, player.HandCardCount, player.HasLeftMatch)),
                view.Players.Select(player => (player.UserId, player.HandCardCount, player.HasLeftMatch)));
        }
    }
}
