using System;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchPlayAuthorizationTests
    {
        private const int MinimumPlayerCount = 3;
        private const int OutsiderUserId = 99;
        private const int OtherMatchFirstUserId = 11;
        private const string OutsiderChannelId = "outsider";
        private const string OtherChannelId = "other";
        private const string UnknownToken = "unknown-token";
        private const int UndefinedCardValue = 99;

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(UnknownToken)]
        public void SubscribeToMatch_WithInvalidToken_RejectsWithInvalidSession(string sessionToken)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = MatchPlayScenario.CallerWithToken(sessionToken);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                caller, scenario.MatchId, scenario.CallbackOf(scenario.CreatorUserId));

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithoutChannelId_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionChannelCaller caller = new SessionChannelCaller(scenario.TokenOf(
                scenario.CreatorUserId), string.Empty);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                caller, scenario.MatchId, scenario.CallbackOf(scenario.CreatorUserId));

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithNullCallback_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                scenario.MatchCallerOf(scenario.CreatorUserId), scenario.MatchId, null);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithChannelOfAnotherPlayer_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            int guestUserId = scenario.UserIds[1];
            scenario.Subscribe(scenario.CreatorUserId);
            SessionChannelCaller stolenChannel = new SessionChannelCaller(
                scenario.TokenOf(guestUserId), MatchPlayScenario.MatchChannelPrefix + scenario.CreatorUserId);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                stolenChannel, scenario.MatchId, scenario.CallbackOf(guestUserId));

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithUserOutsideMatch_RejectsWithNotInMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionEnd replacedSession;
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OutsiderUserId, "Outsider"),
                out string outsiderToken, out replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(outsiderToken, OutsiderChannelId);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                caller, scenario.MatchId, new MatchCallbackStub());

            Assert.Equal(MatchErrorKeys.NotInMatch, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithUnknownMatchId_RejectsWithNotInMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                scenario.MatchCallerOf(scenario.CreatorUserId), Guid.NewGuid(), new MatchCallbackStub());

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_WithMatchIdOfAnotherMatch_RejectsWithNotInMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchPlayScenario otherMatch = scenario.CreateAnotherMatch(MinimumPlayerCount, OtherMatchFirstUserId);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                scenario.MatchCallerOf(scenario.CreatorUserId), otherMatch.MatchId, new MatchCallbackStub());

            Assert.NotEqual(scenario.MatchId, otherMatch.MatchId);
            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_AfterPlayerLeftRoom_RejectsWithNotInMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            int leavingUserId = scenario.UserIds[1];
            scenario.Registry.LeaveRoom(scenario.TokenOf(leavingUserId), out _);

            MatchDelivery delivery = scenario.Subscribe(leavingUserId);

            Assert.NotNull(scenario.Registry.FindMatchOfParticipant(scenario.MatchId, leavingUserId));
            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void SubscribeToMatch_AfterSessionEnded_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionEnd sessionEnd;
            scenario.Registry.EndSession(scenario.TokenOf(scenario.CreatorUserId), out sessionEnd);

            MatchDelivery delivery = scenario.Subscribe(scenario.CreatorUserId);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_WithoutSubscription_RejectsWithNotSubscribed()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotSubscribed, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(UnknownToken)]
        public void PlaceCard_WithInvalidToken_RejectsWithInvalidSession(string sessionToken)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            SessionChannelCaller caller = MatchPlayScenario.CallerWithToken(sessionToken);

            MatchDelivery delivery = scenario.Registry.PlaceCard(caller, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_WithAnotherChannelThanSubscribed_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            SessionChannelCaller caller = new SessionChannelCaller(scenario.TokenOf(
                scenario.CreatorUserId), OtherChannelId);

            MatchDelivery delivery = scenario.Registry.PlaceCard(caller, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(MatchPlayScenario.InitialVersion, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Fact]
        public void PlaceCard_WithChannelOfAnotherPlayer_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.TokenOf(scenario.UserIds[1]), MatchPlayScenario.MatchChannelPrefix + scenario.CreatorUserId);

            MatchDelivery delivery = scenario.Registry.PlaceCard(caller, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_AfterPlayerLeftRoom_RejectsWithNotSubscribed()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.CreatorUserId), out _);

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotSubscribed, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void PlaceCard_WithUndefinedCardKind_RejectsWithCardNotValid()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            MatchDelivery delivery = scenario.Place(scenario.CreatorUserId, (MatchCardKind)UndefinedCardValue);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.CardNotValid, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(MatchPlayScenario.InitialVersion, scenario.ReadVersionAs(scenario.CreatorUserId));
        }
    }
}
