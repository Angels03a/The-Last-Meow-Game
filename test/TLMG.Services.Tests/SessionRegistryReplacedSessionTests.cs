using Xunit;

using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryReplacedSessionTests
    {
        private const int PlayerUserId = 1;
        private const string PlayerNickname = "Player";
        private const string OldFriendsChannelId = "oldFriends";
        private const string NewFriendsChannelId = "newFriends";
        private const string UnknownFriendsChannelId = "unknown";

        [Fact]
        public void StartSession_WithRepeatedAccount_ReturnsFriendsCallbackOfReplacedSession()
        {
            SessionRegistry registry = new SessionRegistry();
            FriendsCallbackStub oldCallback = new FriendsCallbackStub();
            StartSubscribedSession(registry, oldCallback, OldFriendsChannelId);

            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname),
                out _, out SessionEnd replacedSession));

            Assert.NotNull(replacedSession);
            Assert.Same(oldCallback, replacedSession.FriendsCallback);
        }

        [Fact]
        public void StartSession_WithReplacedSessionWithoutFriendsChannel_ReturnsNullCallback()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname),
                out _, out SessionEnd firstReplacedSession));

            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname),
                out _, out SessionEnd replacedSession));

            Assert.NotNull(replacedSession);
            Assert.Null(replacedSession.FriendsCallback);
        }

        [Fact]
        public void TryEndSessionByFriendsChannel_WithReplacedChannel_KeepsCurrentSession()
        {
            SessionRegistry registry = new SessionRegistry();
            StartSubscribedSession(registry, new FriendsCallbackStub(), OldFriendsChannelId);
            string newToken = StartSubscribedSession(registry, new FriendsCallbackStub(), NewFriendsChannelId);

            bool wasEnded = registry.TryEndSessionByFriendsChannel(OldFriendsChannelId, out SessionEnd sessionEnd);

            Assert.False(wasEnded);
            Assert.True(registry.TryFindSessionByToken(newToken, out PlayerSession currentSession));
        }

        [Fact]
        public void TryEndSessionByFriendsChannel_WithCurrentChannel_PreservesSession()
        {
            SessionRegistry registry = new SessionRegistry();
            string token = StartSubscribedSession(registry, new FriendsCallbackStub(), NewFriendsChannelId);

            bool wasEnded = registry.TryEndSessionByFriendsChannel(NewFriendsChannelId, out SessionEnd sessionEnd);

            Assert.True(wasEnded);
            Assert.True(registry.TryFindSessionByToken(token, out PlayerSession endedSession));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(UnknownFriendsChannelId)]
        public void TryEndSessionByFriendsChannel_WithUnknownChannel_ReturnsFalse(string channelId)
        {
            SessionRegistry registry = new SessionRegistry();
            StartSubscribedSession(registry, new FriendsCallbackStub(), NewFriendsChannelId);

            bool wasEnded = registry.TryEndSessionByFriendsChannel(channelId, out SessionEnd sessionEnd);

            Assert.False(wasEnded);
        }

        private static string StartSubscribedSession(
            SessionRegistry registry,
            FriendsCallbackStub callback,
            string channelId)
        {
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, channelId),
                callback, new int[0]);

            return token;
        }
    }
}