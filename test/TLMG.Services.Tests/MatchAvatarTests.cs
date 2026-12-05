using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class MatchAvatarTests
    {
        private const int First = MatchStateScenarios.FirstPlayerId;
        private const int Second = MatchStateScenarios.SecondPlayerId;
        private const int Third = MatchStateScenarios.ThirdPlayerId;
        private const int PlayerCount = 3;
        private const int ZeroPoints = 0;
        private const string FirstAvatarKey = MatchStateScenarios.FirstAvatarKey;
        private const string SecondAvatarKey = MatchStateScenarios.SecondAvatarKey;
        private const string ReplacementNickname = "Replacement";
        private const string ReplacementChannelId = "replacement-match";

        [Fact]
        public void CreateMatchView_WithDifferentAvatars_ProjectsPublicIdentity()
        {
            MatchState matchState = MatchStateScenarios.CreateStarted();
            MatchViewContext context = MatchStateScenarios.CreateContext(matchState, null);

            MatchView firstView = MatchViewHelper.CreateMatchView(context, First);
            MatchView secondView = MatchViewHelper.CreateMatchView(context, Second);

            Assert.Equal(FirstAvatarKey, FindAvatar(firstView, First));
            Assert.Equal(SecondAvatarKey, FindAvatar(firstView, Second));
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, FindAvatar(firstView, Third));
            Assert.Equal(FirstAvatarKey, FindAvatar(secondView, First));
            Assert.Equal(SecondAvatarKey, FindAvatar(secondView, Second));
        }

        [Fact]
        public void CreateMatchView_WhenMatchFinishes_ProjectsAvatarWithEachStanding()
        {
            MatchState matchState = MatchStateScenarios.ReachMatchFinished();
            MatchViewContext context = MatchStateScenarios.CreateContext(matchState, null, Array.Empty<int>());

            MatchView view = MatchViewHelper.CreateMatchView(context, First);

            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(PlayerCount, view.FinalStandings.Count);
            Assert.Equal(FirstAvatarKey, FindStanding(view, First).AvatarKey);
            Assert.Equal(SecondAvatarKey, FindStanding(view, Second).AvatarKey);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, FindStanding(view, Third).AvatarKey);
        }

        [Fact]
        public void CreateMatchView_WithGuestStanding_KeepsDefaultAvatarAndZeroPoints()
        {
            MatchState matchState = MatchStateScenarios.ReachMatchFinished();
            MatchViewContext context = MatchStateScenarios.CreateContext(matchState, null, new[] { Third });

            MatchView view = MatchViewHelper.CreateMatchView(context, First);
            MatchStandingView guestStanding = FindStanding(view, Third);

            Assert.Equal(AvatarCatalog.DefaultAvatarKey, guestStanding.AvatarKey);
            Assert.Equal(ZeroPoints, guestStanding.Points);
        }

        [Fact]
        public void RequestMatchStart_WithUpdatedProfile_CapturesPersistedAvatar()
        {
            const string CreatorChannelId = "creator";
            const string SecondChannelId = "lobby2";
            const string ThirdChannelId = "lobby3";
            const int CountdownSeconds = 3;
            ManualUtcClock clock = new ManualUtcClock();
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            LobbyScenario lobby = new LobbyScenario(registry);
            SessionChannelCaller creator = new SessionChannelCaller(lobby.CreatorToken, CreatorChannelId);
            SessionChannelCaller second = new SessionChannelCaller(lobby.Authorize(Second), SecondChannelId);
            SessionChannelCaller third = new SessionChannelCaller(lobby.Authorize(Third), ThirdChannelId);
            registry.EnterRoom(second, lobby.RoomId, null);
            registry.EnterRoom(third, lobby.RoomId, null);
            Assert.True(registry.TryUpdateProfile(lobby.CreatorToken, ReplacementNickname, FirstAvatarKey));
            registry.ChangeCardsPerPlayer(creator, lobby.RoomId, MatchStateScenarios.CardsPerPlayerCount);
            registry.ChangePlayerReadiness(creator, lobby.RoomId, true);
            registry.ChangePlayerReadiness(second, lobby.RoomId, true);
            LobbyMembershipChange ready = registry.ChangePlayerReadiness(third, lobby.RoomId, true);
            clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange started = lobby.MatchStart.RequestMatchStart(
                creator, lobby.RoomId, ready.Room.Start.CountdownId);
            SessionChannelCaller caller = new SessionChannelCaller(lobby.CreatorToken, ReplacementChannelId);
            MatchDelivery delivery = registry.SubscribeToMatch(caller, started.Room.Start.MatchId.Value,
                new MatchCallbackStub());
            MatchView view = Assert.Single(delivery.ViewDeliveries).MatchView;

            Assert.Equal(LobbyChangeStatus.Applied, started.Status);
            Assert.Equal(FirstAvatarKey, FindAvatar(view, First));
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, FindAvatar(view, Second));
        }

        [Fact]
        public void SubscribeToMatch_AfterSessionReplacement_KeepsMatchAvatar()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            PlayerSession replacement = PlayerSession.CreateRegistered(userId, ReplacementNickname, FirstAvatarKey);
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                replacement,
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(token, ReplacementChannelId);
            MatchCallbackStub callback = new MatchCallbackStub();

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(caller, scenario.MatchId, callback);
            MatchView view = (from item in delivery.ViewDeliveries
                              where ReferenceEquals(item.Callback, callback)
                              select item.MatchView).Single();

            Assert.NotNull(replacedSession);
            Assert.Equal(FirstAvatarKey, replacement.AvatarKey);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, FindAvatar(view, userId));
        }

        [Fact]
        public void LeaveRoom_WithActiveMatch_KeepsDepartedPlayerAvatar()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount);
            scenario.SubscribeAll();
            string departingToken = scenario.TokenOf(Second);

            scenario.Registry.LeaveRoom(departingToken, out _);
            MatchView view = scenario.ReadViewAs(First);
            MatchPlayerView departedPlayer = (from player in view.Players
                                              where player.UserId == Second
                                              select player).Single();

            Assert.True(departedPlayer.HasLeftMatch);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, departedPlayer.AvatarKey);
        }

        [Fact]
        public void MatchViewSerialization_WithAvatars_PreservesPlayerAndStandingKeys()
        {
            MatchState matchState = MatchStateScenarios.ReachMatchFinished();
            MatchViewContext context = MatchStateScenarios.CreateContext(matchState, null, Array.Empty<int>());
            MatchView source = MatchViewHelper.CreateMatchView(context, First);
            DataContractSerializer serializer = new DataContractSerializer(typeof(MatchView));

            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, source);
                stream.Position = 0;
                MatchView restored = (MatchView)serializer.ReadObject(stream);

                Assert.Equal(FirstAvatarKey, FindAvatar(restored, First));
                Assert.Equal(SecondAvatarKey, FindStanding(restored, Second).AvatarKey);
            }
        }

        private static string FindAvatar(MatchView view, int userId)
        {
            string avatarKey = (from player in view.Players
                                where player.UserId == userId
                                select player.AvatarKey).Single();

            return avatarKey;
        }

        private static MatchStandingView FindStanding(MatchView view, int userId)
        {
            MatchStandingView standing = (from entry in view.FinalStandings
                                          where entry.UserId == userId
                                          select entry).Single();

            return standing;
        }
    }
}