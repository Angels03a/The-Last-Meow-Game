using Xunit;

using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryFriendsTests
    {
        [Fact]
        public void FindFriendsCallbackOfUser_WithOnlineUser_ReturnsItsCallback()
        {
            FriendsScenario scenario = new FriendsScenario();

            object actual = scenario.Registry.FindFriendsCallbackOfUser(FriendsScenario.AlphaUserId);

            Assert.Same(scenario.AlphaCallback, actual);
        }

        [Theory]
        [InlineData(FriendsScenario.CharlieUserId)]
        [InlineData(99)]
        public void FindFriendsCallbackOfUser_WithOfflineOrUnknownUser_ReturnsNull(int userId)
        {
            FriendsScenario scenario = new FriendsScenario();

            object actual = scenario.Registry.FindFriendsCallbackOfUser(userId);

            Assert.Null(actual);
        }

        [Fact]
        public void AddFriendshipToOnlineChannels_WithBothOnline_ReturnsBothCallbacks()
        {
            FriendsScenario scenario = new FriendsScenario();

            FriendsAddition actual = scenario.Registry.AddFriendshipToOnlineChannels(
                FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId);

            Assert.True(actual.IsFirstOnline);
            Assert.True(actual.IsSecondOnline);
            Assert.Same(scenario.AlphaCallback, actual.FirstCallback);
            Assert.Same(scenario.BravoCallback, actual.SecondCallback);
            Assert.Equal(0, scenario.AlphaCallback.OtherCallCount);
            Assert.Equal(0, scenario.BravoCallback.OtherCallCount);
        }

        [Fact]
        public void AddFriendshipToOnlineChannels_WithOneOffline_ReturnsNullCallbackForIt()
        {
            FriendsScenario scenario = new FriendsScenario();

            FriendsAddition actual = scenario.Registry.AddFriendshipToOnlineChannels(
                FriendsScenario.AlphaUserId, FriendsScenario.CharlieUserId);

            Assert.True(actual.IsFirstOnline);
            Assert.False(actual.IsSecondOnline);
            Assert.Null(actual.SecondCallback);
        }

        [Fact]
        public void AddFriendshipToOnlineChannels_AfterAdding_RefreshesPresenceRecipients()
        {
            FriendsScenario scenario = new FriendsScenario();
            scenario.Registry.AddFriendshipToOnlineChannels(FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId);

            bool wasEnded = scenario.Registry.EndSession(scenario.BravoToken, out SessionEnd sessionEnd);

            Assert.True(wasEnded);
            Assert.Contains(scenario.AlphaCallback, sessionEnd.PresenceRecipientCallbacks);
        }
    }
}
