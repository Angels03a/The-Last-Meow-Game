using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionNotificationHelperTests
    {
        private const int PlayerUserId = 1;
        private const string PlayerNickname = "Player";
        private const string FriendsChannelId = "friends";

        [Fact]
        public void CreateReplacedSessionNotifications_WithNonChannelCallback_AddsNothingAndDoesNotFail()
        {
            SessionRegistry registry = new SessionRegistry();
            string token = registry.StartRegisteredSession(
                PlayerUserId, PlayerNickname, out SessionEnd firstReplacedSession);
            registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, FriendsChannelId),
                new FriendsCallbackStub(), new int[0]);
            registry.StartRegisteredSession(PlayerUserId, PlayerNickname, out SessionEnd replacedSession);
            IReadOnlyList<Action> notifications = null;

            Exception thrown = Record.Exception(
                () => notifications = SessionNotificationHelper.CreateReplacedSessionNotifications(replacedSession));

            Assert.Null(thrown);
            Assert.Empty(notifications);
        }

        [Fact]
        public void CreateReplacedSessionNotifications_WithNullSession_ReturnsNoNotifications()
        {
            IReadOnlyList<Action> notifications = SessionNotificationHelper.CreateReplacedSessionNotifications(null);

            Assert.Empty(notifications);
        }
    }
}