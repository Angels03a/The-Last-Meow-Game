using System;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class MatchServiceBettingTests
    {
        private const int MinimumPlayerCount = 3;
        private const int TwoCards = 2;
        private const int OneCard = 1;

        [Fact]
        public void PlaceBet_ByThePlayerInTurn_DeliversOneViewPerSubscribedCallback()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            MatchService service = new MatchService(scenario.Registry);
            int viewsBefore = scenario.CallbackOf(scenario.UserIds[1]).Views.Count;

            ResultWithNotification<OperationResult> result =
                service.PlaceBet(scenario.MatchCallerOf(scenario.UserIds[0]), TwoCards);
            RunNotifications(result);

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(MinimumPlayerCount, result.Notifications.Count);
            Assert.Equal(viewsBefore + 1, scenario.CallbackOf(scenario.UserIds[1]).Views.Count);
            Assert.Equal(TwoCards, scenario.CallbackOf(scenario.UserIds[1]).LastView.CurrentBet);
        }

        [Fact]
        public void PlaceBet_OutOfTurn_ReturnsTheErrorKeyAndNotifiesNobody()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            MatchService service = new MatchService(scenario.Registry);

            ResultWithNotification<OperationResult> result =
                service.PlaceBet(scenario.MatchCallerOf(scenario.UserIds[1]), OneCard);

            Assert.False(result.OperationResult.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, result.OperationResult.ErrorKey);
            Assert.Empty(result.Notifications);
        }

        [Fact]
        public void WithdrawFromBet_AfterABetIsOpen_AcceptsAndNotifiesEveryone()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            MatchService service = new MatchService(scenario.Registry);
            scenario.PlaceBet(scenario.UserIds[0], OneCard);

            ResultWithNotification<OperationResult> result =
                service.WithdrawFromBet(scenario.MatchCallerOf(scenario.UserIds[1]));
            RunNotifications(result);

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(MinimumPlayerCount, result.Notifications.Count);
        }

        [Fact]
        public void WithdrawFromBet_WithoutABet_ReturnsTheErrorKey()
        {
            MatchPlayScenario scenario = StartWithOneCardEach();
            MatchService service = new MatchService(scenario.Registry);

            ResultWithNotification<OperationResult> result =
                service.WithdrawFromBet(scenario.MatchCallerOf(scenario.UserIds[0]));

            Assert.Equal(MatchErrorKeys.NoBetInProgress, result.OperationResult.ErrorKey);
        }

        private static MatchPlayScenario StartWithOneCardEach()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.PlaceOneSafeCardEach();

            return scenario;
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
