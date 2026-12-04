using System;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class MatchServiceTests
    {
        private const int MinimumPlayerCount = 3;
        private const int OneView = 1;
        private const int GuestIndex = 1;

        [Fact]
        public void SubscribeToMatch_WithParticipant_ReturnsSuccessAndOwnViewNotification()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchService service = new MatchService(scenario.Registry);
            MatchCallbackStub callback = scenario.CallbackOf(scenario.CreatorUserId);

            ResultWithNotification<OperationResult> result =
                service.SubscribeToMatch(scenario.MatchCallerOf(scenario.CreatorUserId), scenario.MatchId, callback);
            RunNotifications(result);

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(string.Empty, result.OperationResult.ErrorKey);
            Assert.Single(callback.Views);
            Assert.Equal(scenario.MatchId, callback.LastView.MatchId);
        }

        [Fact]
        public void SubscribeToMatch_WithInvalidToken_ReturnsErrorKeyAndNoNotifications()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchService service = new MatchService(scenario.Registry);
            MatchCallbackStub callback = new MatchCallbackStub();

            ResultWithNotification<OperationResult> result = service.SubscribeToMatch(
                MatchPlayScenario.CallerWithToken("invalid"), scenario.MatchId, callback);
            RunNotifications(result);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.OperationResult.ErrorKey);
            Assert.Empty(callback.Views);
        }

        [Fact]
        public void PlaceCard_InTurn_DeliversDifferentViewToEachSubscribedCallback()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchService service = new MatchService(scenario.Registry);
            scenario.SubscribeAll();
            int guestUserId = scenario.UserIds[GuestIndex];
            int viewsBefore = scenario.CallbackOf(guestUserId).Views.Count;

            ResultWithNotification<OperationResult> result =
                service.PlaceCard(scenario.MatchCallerOf(scenario.CreatorUserId), MatchCardKind.Safe);
            RunNotifications(result);

            Assert.True(result.OperationResult.IsSuccess);
            MatchView creatorView = scenario.CallbackOf(scenario.CreatorUserId).LastView;
            MatchView guestView = scenario.CallbackOf(guestUserId).LastView;
            Assert.Equal(viewsBefore + OneView, scenario.CallbackOf(guestUserId).Views.Count);
            Assert.Equal(creatorView.Version, guestView.Version);
            Assert.NotEqual(creatorView.OwnHandCards.Count, guestView.OwnHandCards.Count);
            Assert.Empty(guestView.OwnPileCards);
        }

        [Fact]
        public void PlaceCard_OutOfTurn_ReturnsErrorKeyAndNotifiesNobody()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchService service = new MatchService(scenario.Registry);
            scenario.SubscribeAll();
            int guestUserId = scenario.UserIds[GuestIndex];
            int viewsBefore = scenario.CallbackOf(scenario.CreatorUserId).Views.Count;

            ResultWithNotification<OperationResult> result =
                service.PlaceCard(scenario.MatchCallerOf(guestUserId), MatchCardKind.Safe);
            RunNotifications(result);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
            Assert.Equal(viewsBefore, scenario.CallbackOf(scenario.CreatorUserId).Views.Count);
        }

        [Fact]
        public void RemoveMatchChannel_WithCurrentCallback_StopsFutureViewsForThatPlayer()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchService service = new MatchService(scenario.Registry);
            scenario.SubscribeAll();
            int closingUserId = scenario.UserIds[GuestIndex];
            int viewsBefore = scenario.CallbackOf(closingUserId).Views.Count;
            System.Collections.Generic.IReadOnlyList<Action> pauseNotifications = service.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + closingUserId, scenario.CallbackOf(closingUserId));
            foreach (Action notification in pauseNotifications)
            {
                notification();
            }

            ResultWithNotification<OperationResult> result =
                service.PlaceCard(scenario.MatchCallerOf(scenario.CreatorUserId), MatchCardKind.Safe);
            RunNotifications(result);

            Assert.Equal(viewsBefore, scenario.CallbackOf(closingUserId).Views.Count);
            Assert.Equal(MinimumPlayerCount - OneView, pauseNotifications.Count);
            Assert.False(result.OperationResult.IsSuccess);
            Assert.Empty(result.Notifications);
        }

        private static void RunNotifications(ResultWithNotification<OperationResult> result)
        {
            Action[] notifications = result.Notifications.ToArray();
            foreach (Action notification in notifications)
            {
                notification();
            }
        }
    }
}
