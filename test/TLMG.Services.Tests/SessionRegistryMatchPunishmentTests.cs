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
        public void ChoosePunishmentCard_WhenAnUninvolvedPlayerIsDisconnected_IsAcceptedForTheChooser()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int punishedUserId = scenario.UserIds[0];
            int chooserUserId = scenario.UserIds[1];
            int bystanderUserId = scenario.UserIds[2];
            int versionBefore = scenario.ReadVersionAs(chooserUserId);
            IReadOnlyList<MatchViewDelivery> loss;
            bool wasRemoved = scenario.Registry.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + bystanderUserId, scenario.CallbackOf(bystanderUserId), out loss);
            Assert.True(wasRemoved);
            Assert.All(loss, viewDelivery => Assert.Equal(
                MatchRoundPhase.PunishmentPending, viewDelivery.MatchView.Phase));
            Assert.All(loss, viewDelivery => Assert.Equal(MatchPunishmentResolution.Pending,
                viewDelivery.MatchView.Challenge.PunishmentResolution));

            MatchDelivery delivery = scenario.Choose(chooserUserId, 0);

            Assert.True(delivery.IsSuccess);
            Assert.Equal(2, delivery.ViewDeliveries.Count);
            Assert.DoesNotContain(scenario.CallbackOf(bystanderUserId), MatchPlayScenario.RecipientsOf(delivery));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                versionBefore + 2, viewDelivery.MatchView.Version));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                SecondRound, viewDelivery.MatchView.RoundNumber));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Null(viewDelivery.MatchView.Punishment));
            MatchView punishedView = ViewOf(delivery, scenario, punishedUserId);
            Assert.Equal(LivesAfterOnePunishment, punishedView.OwnHandCards.Count);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, punishedView.Challenge.PunishmentResolution);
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
            scenario.ReachChallengeReady(MatchCardKind.FatalCat, 2);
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
                scenario.ReachChallengeReady(MatchCardKind.FatalCat, 2);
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
            return delivery.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(userId))).MatchView;
        }
    }
}
