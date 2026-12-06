using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchPlayTests
    {
        private const int MinimumPlayerCount = 3;
        private const int SecondVersion = 2;
        private const int ThirdVersion = 3;
        private const int FatalCatsInHand = 1;
        private const int SafeCardsInHand = 3;
        private const int FirstRoundNumber = 1;
        private const int NoCards = 0;
        private const int OneCard = 1;
        private const int FullHandCount = MatchPlayScenario.CardsPerPlayerCount;
        private const int AfterFirstLapVersion = MatchPlayScenario.InitialVersion + MinimumPlayerCount;
        private const int SurvivorFirstUserId = 6;
        private const string SecondChannelId = "second";
        private const int FourthVersion = 4;

        [Fact]
        public void SubscribeToMatch_WithParticipant_AcceptsAndDeliversOwnView()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchDelivery delivery = scenario.Subscribe(scenario.CreatorUserId);

            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            MatchViewDelivery viewDelivery = Assert.Single(delivery.ViewDeliveries);
            Assert.Same(scenario.CallbackOf(scenario.CreatorUserId), viewDelivery.Callback);
            MatchView view = viewDelivery.MatchView;
            Assert.Equal(scenario.MatchId, view.MatchId);
            Assert.Equal(MatchPlayScenario.InitialVersion, view.Version);
            Assert.Equal(FirstRoundNumber, view.RoundNumber);
            Assert.Equal(MatchRoundPhase.PlacingCards, view.Phase);
            Assert.Equal(scenario.CreatorUserId, view.PlayerInTurnUserId);
        }

        [Fact]
        public void SubscribeToMatch_WithParticipant_ViewListsPlayersWithCountsInTurnOrder()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchView view = scenario.Subscribe(scenario.UserIds[1]).ViewDeliveries[0].MatchView;

            Assert.Equal(scenario.UserIds, view.Players.Select(player => player.UserId));
            Assert.All(view.Players, player => Assert.Equal(FullHandCount, player.HandCardCount));
            Assert.All(view.Players, player => Assert.Equal(NoCards, player.PileCardCount));
            Assert.All(view.Players, player => Assert.False(player.IsEliminated));
            Assert.Equal(
                scenario.UserIds.Select(userId => MatchPlayScenario.NicknamePrefix + userId),
                view.Players.Select(player => player.Nickname));
        }

        [Fact]
        public void SubscribeToMatch_WithParticipant_ViewContainsOwnHandInOrder()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchView view = scenario.Subscribe(scenario.CreatorUserId).ViewDeliveries[0].MatchView;

            Assert.Equal(FatalCatsInHand, view.OwnHandCards.Count(card => card == MatchCardKind.FatalCat));
            Assert.Equal(SafeCardsInHand, view.OwnHandCards.Count(card => card == MatchCardKind.Safe));
            Assert.Empty(view.OwnPileCards);
        }

        [Fact]
        public void SubscribeToMatch_WithSeveralRecipients_EachViewBelongsToItsRecipient()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            MatchView creatorView = scenario.Subscribe(scenario.CreatorUserId).ViewDeliveries[0].MatchView;
            MatchView guestView = scenario.Subscribe(scenario.UserIds[1]).ViewDeliveries[0].MatchView;

            Assert.Equal(new[] { MatchCardKind.Safe }, creatorView.OwnPileCards);
            Assert.Equal(MatchPlayScenario.CardsPerPlayerCount - OneCard, creatorView.OwnHandCards.Count);
            Assert.Empty(guestView.OwnPileCards);
            Assert.Equal(MatchPlayScenario.CardsPerPlayerCount, guestView.OwnHandCards.Count);
        }

        [Fact]
        public void MatchPlayerView_Properties_OnlyRevealedPileCardsCarryCardKinds()
        {
            PropertyInfo[] properties = typeof(MatchPlayerView).GetProperties();

            string[] propertiesWithCards = properties
                .Where(property => property.PropertyType.IsGenericType)
                .Select(property => property.Name)
                .ToArray();

            Assert.Equal(new[] { nameof(MatchPlayerView.RevealedPileCards) }, propertiesWithCards);
        }

        [Fact]
        public void SubscribeToMatch_TwiceSequentially_KeepsOneSubscriptionAndSameVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.Subscribe(scenario.CreatorUserId);

            MatchDelivery secondDelivery = scenario.Subscribe(scenario.CreatorUserId);
            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.Equal(MatchPlayScenario.InitialVersion, secondDelivery.ViewDeliveries[0].MatchView.Version);
            Assert.Single(placement.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithNewCallback_ReplacesPreviousCallback()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchCallbackStub oldCallback = new MatchCallbackStub();
            MatchCallbackStub newCallback = new MatchCallbackStub();
            SessionChannelCaller oldCaller = scenario.MatchCallerOf(scenario.CreatorUserId);
            SessionChannelCaller newCaller = new SessionChannelCaller(scenario.TokenOf(
                scenario.CreatorUserId), SecondChannelId);
            scenario.Registry.SubscribeToMatch(oldCaller, scenario.MatchId, oldCallback);
            scenario.Registry.SubscribeToMatch(newCaller, scenario.MatchId, newCallback);

            MatchDelivery placement = scenario.Registry.PlaceCard(newCaller, MatchCardKind.Safe);

            Assert.True(placement.IsSuccess);
            Assert.Null(placement.ErrorKey);
            MatchViewDelivery viewDelivery = Assert.Single(placement.ViewDeliveries);
            Assert.Same(newCallback, viewDelivery.Callback);
        }

        [Fact]
        public void PlaceCard_WithOldChannelAfterReplacement_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.Subscribe(scenario.CreatorUserId);
            SessionChannelCaller newCaller = new SessionChannelCaller(scenario.TokenOf(
                scenario.CreatorUserId), SecondChannelId);
            scenario.Registry.SubscribeToMatch(newCaller, scenario.MatchId, new MatchCallbackStub());

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_OutOfTurn_RejectsWithoutChangingVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int guestUserId = scenario.UserIds[1];

            MatchDelivery delivery = scenario.Place(guestUserId, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(MatchPlayScenario.InitialVersion, scenario.ReadVersionAs(guestUserId));
            Assert.Equal(scenario.CreatorUserId, scenario.ReadViewAs(guestUserId).PlayerInTurnUserId);
        }

        [Fact]
        public void PlaceCard_WithCardAlreadyPlaced_RejectsWithCardNotInHand()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            PlaceInTurnOrder(scenario, MatchCardKind.FatalCat, MinimumPlayerCount);

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.FatalCat);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.CardNotInHand, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(AfterFirstLapVersion, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Fact]
        public void PlaceCard_WithEmptyHand_RejectsWithHandEmpty()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            PlaceInTurnOrder(scenario, MatchCardKind.FatalCat, MinimumPlayerCount);
            PlaceInTurnOrder(scenario, MatchCardKind.Safe, MinimumPlayerCount * SafeCardsInHand);

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.HandEmpty, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_InTurn_RaisesVersionAndPassesTurn()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int guestUserId = scenario.UserIds[1];

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                SecondVersion, viewDelivery.MatchView.Version));
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                guestUserId, viewDelivery.MatchView.PlayerInTurnUserId));
        }

        [Fact]
        public void PlaceCard_InTurn_NotifiesEverySubscribedPlayerWithDifferentViews()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.Equal(
                scenario.UserIds.Select(scenario.CallbackOf),
                delivery.ViewDeliveries.Select(viewDelivery => viewDelivery.Callback));
            MatchView creatorView = delivery.ViewDeliveries[0].MatchView;
            MatchView guestView = delivery.ViewDeliveries[1].MatchView;
            Assert.Equal(new[] { MatchCardKind.Safe }, creatorView.OwnPileCards);
            Assert.Empty(guestView.OwnPileCards);
            Assert.NotEqual(creatorView.OwnHandCards.Count, guestView.OwnHandCards.Count);
        }

        [Fact]
        public void PlaceCard_InTurn_PublicPartOfEveryViewIsTheSame()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.True(delivery.IsSuccess);
            Assert.Equal(scenario.UserIds.Select(scenario.CallbackOf), MatchPlayScenario.RecipientsOf(delivery));
            MatchPlayerView creatorEntry = delivery.ViewDeliveries[1].MatchView.Players[0];
            Assert.Equal(scenario.CreatorUserId, creatorEntry.UserId);
            Assert.Equal(OneCard, creatorEntry.PileCardCount);
            Assert.Equal(MatchPlayScenario.CardsPerPlayerCount - OneCard, creatorEntry.HandCardCount);
            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                OneCard, viewDelivery.MatchView.Players[0].PileCardCount));
        }

        [Fact]
        public void PlaceCard_WithOnlySomePlayersSubscribed_NotifiesOnlySubscribed()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.Subscribe(scenario.CreatorUserId);
            scenario.Subscribe(scenario.UserIds[2]);

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.Equal(
                new[] { scenario.CallbackOf(scenario.CreatorUserId), scenario.CallbackOf(scenario.UserIds[2]) },
                delivery.ViewDeliveries.Select(viewDelivery => viewDelivery.Callback));
        }

        [Fact]
        public void PlaceCard_RepeatedByTheSamePlayer_RejectsSecondAndKeepsVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            MatchDelivery secondDelivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.NotNull(secondDelivery);
            Assert.False(secondDelivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, secondDelivery.ErrorKey);
            Assert.Empty(secondDelivery.ViewDeliveries);
            Assert.Equal(SecondVersion, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Fact]
        public void PlaceCard_InConsecutiveTurns_RaisesVersionByOneEach()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            MatchDelivery delivery = scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);

            Assert.All(delivery.ViewDeliveries, viewDelivery => Assert.Equal(
                ThirdVersion, viewDelivery.MatchView.Version));
        }

        [Fact]
        public void RemoveMatchChannel_WithOldCallbackAfterReplacement_KeepsNewSubscription()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchCallbackStub oldCallback = new MatchCallbackStub();
            SessionChannelCaller oldCaller = scenario.MatchCallerOf(scenario.CreatorUserId);
            SessionChannelCaller newCaller = new SessionChannelCaller(scenario.TokenOf(
                scenario.CreatorUserId), SecondChannelId);
            scenario.Registry.SubscribeToMatch(oldCaller, scenario.MatchId, oldCallback);
            MatchCallbackStub newCallback = scenario.CallbackOf(scenario.CreatorUserId);
            scenario.Registry.SubscribeToMatch(newCaller, scenario.MatchId, newCallback);

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(oldCaller.ChannelId, oldCallback);

            Assert.False(wasRemoved);
            Assert.Null(scenario.Registry.PlaceCard(newCaller, MatchCardKind.Safe).ErrorKey);
        }

        [Fact]
        public void RemoveMatchChannel_WithOldCallbackOnSameChannel_KeepsNewCallback()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchCallbackStub oldCallback = new MatchCallbackStub();
            SessionChannelCaller caller = scenario.MatchCallerOf(scenario.CreatorUserId);
            scenario.Registry.SubscribeToMatch(caller, scenario.MatchId, oldCallback);
            scenario.Subscribe(scenario.CreatorUserId);

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(caller.ChannelId, oldCallback);

            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);
            MatchViewDelivery viewDelivery = Assert.Single(placement.ViewDeliveries);
            Assert.False(wasRemoved);
            Assert.Same(scenario.CallbackOf(scenario.CreatorUserId), viewDelivery.Callback);
        }

        [Fact]
        public void RemoveMatchChannel_AfterSameChannelResubscribed_LeavesRegistryClean()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.Subscribe(scenario.CreatorUserId);
            scenario.Subscribe(scenario.CreatorUserId);

            bool wasRemoved = scenario.CloseMatchChannelOf(scenario.CreatorUserId);

            Assert.True(wasRemoved);
            Assert.False(scenario.CloseMatchChannelOf(scenario.CreatorUserId));
            Assert.Equal(MatchErrorKeys.NotSubscribed, PlaceAsCreator(scenario).ErrorKey);
        }

        [Fact]
        public void RemoveMatchChannel_AfterSameChannelNewCallback_LeavesRegistryClean()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchCallbackStub firstCallback = new MatchCallbackStub();
            SessionChannelCaller caller = scenario.MatchCallerOf(scenario.CreatorUserId);
            scenario.Registry.SubscribeToMatch(caller, scenario.MatchId, firstCallback);
            scenario.Subscribe(scenario.CreatorUserId);

            bool wasOldRemoved = scenario.Registry.RemoveMatchChannel(caller.ChannelId, firstCallback);
            bool wasNewRemoved = scenario.CloseMatchChannelOf(scenario.CreatorUserId);

            Assert.False(wasOldRemoved);
            Assert.True(wasNewRemoved);
            Assert.Equal(MatchErrorKeys.NotSubscribed, PlaceAsCreator(scenario).ErrorKey);
        }

        [Fact]
        public void RemoveMatchChannel_WithCurrentCallback_OnlyRemovesThatSubscription()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int closingUserId = scenario.UserIds[2];
            SessionChannelCaller closingCaller = scenario.MatchCallerOf(closingUserId);

            bool wasRemoved = scenario.CloseMatchChannelOf(closingUserId);

            Assert.True(wasRemoved);
            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);
            Assert.Equal("Match_ReconnectionPending", placement.ErrorKey);
            Assert.DoesNotContain(scenario.CallbackOf(closingUserId), MatchPlayScenario.RecipientsOf(placement));
            Assert.Equal(MatchErrorKeys.NotSubscribed, scenario.Place(closingUserId, MatchCardKind.Safe).ErrorKey);
        }

        [Fact]
        public void RemoveMatchChannel_WhenChannelCloses_KeepsTurnRoundAndParticipantsOfTheMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);
            int closingUserId = scenario.UserIds[1];
            MatchSnapshot before = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, closingUserId);

            scenario.CloseMatchChannelOf(closingUserId);

            MatchSnapshot after = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, closingUserId);
            Assert.Equal(before.PlayerInTurnUserId, after.PlayerInTurnUserId);
            Assert.Equal(before.RoundNumber, after.RoundNumber);
            Assert.Equal(before.ParticipantUserIds, after.ParticipantUserIds);
        }

        [Fact]
        public void RemoveMatchChannel_ThenSubscribeAgain_RaisesTheVersionOncePerTransition()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);
            int closingUserId = scenario.UserIds[1];

            scenario.Registry.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + closingUserId,
                scenario.CallbackOf(closingUserId),
                out IReadOnlyList<MatchViewDelivery> closeDeliveries);
            MatchDelivery returned = scenario.Subscribe(closingUserId);

            Assert.Equal(MinimumPlayerCount - 1, closeDeliveries.Count);
            Assert.All(closeDeliveries, viewDelivery => Assert.Equal(
                SecondVersion + 1, viewDelivery.MatchView.Version));
            Assert.Equal(MinimumPlayerCount, returned.ViewDeliveries.Count);
            Assert.All(returned.ViewDeliveries, viewDelivery => Assert.Equal(
                FourthVersion, viewDelivery.MatchView.Version));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("never-subscribed")]
        public void RemoveMatchChannel_WithUnknownOrEmptyChannel_ReturnsFalse(string channelId)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(channelId, new MatchCallbackStub());

            Assert.False(wasRemoved);
        }

        [Fact]
        public void LeaveRoom_OfSubscribedPlayer_RemovesItsCallbackButKeepsMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leavingUserId = scenario.UserIds[1];
            scenario.Registry.LeaveRoom(scenario.TokenOf(leavingUserId), out _);

            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.DoesNotContain(scenario.CallbackOf(leavingUserId), MatchPlayScenario.RecipientsOf(placement));
            Assert.Equal(MinimumPlayerCount - OneCard, placement.ViewDeliveries.Count);
        }

        [Fact]
        public void EndSession_OfSubscribedPlayer_RemovesItsCallback()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int endingUserId = scenario.UserIds[2];
            SessionEnd sessionEnd;
            scenario.Registry.EndSession(scenario.TokenOf(endingUserId), out sessionEnd);

            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.DoesNotContain(scenario.CallbackOf(endingUserId), MatchPlayScenario.RecipientsOf(placement));
        }

        [Fact]
        public void LeaveRoom_WhenRoomBecomesEmpty_ReleasesMatchForSubscription()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchPlayScenario survivor = scenario.CreateAnotherMatch(MinimumPlayerCount, SurvivorFirstUserId);

            scenario.LeaveAll();

            Assert.Null(scenario.Registry.FindMatchOfParticipant(scenario.MatchId, scenario.CreatorUserId));
            Assert.Null(survivor.Subscribe(survivor.CreatorUserId).ErrorKey);
            Assert.Equal(MatchErrorKeys.NotInMatch, scenario.Subscribe(scenario.CreatorUserId).ErrorKey);
        }

        [Fact]
        public void SubscribeToMatch_AfterMutatingDeliveredView_DoesNotAffectServerState()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchView firstView = scenario.Subscribe(scenario.CreatorUserId).ViewDeliveries[0].MatchView;
            firstView.OwnHandCards.Clear();
            firstView.Players.Clear();

            MatchView secondView = scenario.Subscribe(scenario.CreatorUserId).ViewDeliveries[0].MatchView;

            Assert.Equal(MatchPlayScenario.CardsPerPlayerCount, secondView.OwnHandCards.Count);
            Assert.Equal(MinimumPlayerCount, secondView.Players.Count);
        }

        private static MatchDelivery PlaceAsCreator(MatchPlayScenario scenario)
        {
            return scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);
        }

        private static void PlaceInTurnOrder(MatchPlayScenario scenario, MatchCardKind cardKind, int placementCount)
        {
            int currentIndex = 0;

            for (int placement = 0; placement < placementCount; placement++)
            {
                scenario.Place(scenario.UserIds[currentIndex % scenario.UserIds.Count], cardKind);
                currentIndex++;
            }
        }
    }
}
