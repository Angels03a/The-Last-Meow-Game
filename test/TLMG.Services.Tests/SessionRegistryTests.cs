using System;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Helpers;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryTests
    {
        private const string PlayerNickname = "Player";
        private const string LobbyChannelId = "lobby";
        private const string GuestChannelId = "guest";
        private const string SecondChannelId = "second";
        private const string SeventhChannelId = "seventh";
        private const string FriendsChannelId = "friends";
        private const int SecondUserId = 2;
        private const int SeventhUserId = 7;
        private const int ExpectedRoomPlayerCount = 2;

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void TryLogOut_WithInvalidToken_RejectsWithoutProtectingParticipation(string token)
        {
            SessionRegistry registry = new SessionRegistry();

            bool wasSessionEnded = registry.TryLogOut(
                token, out SessionEnd sessionEnd, out bool hasActiveParticipation);

            Assert.False(wasSessionEnded);
            Assert.Null(sessionEnd);
            Assert.False(hasActiveParticipation);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void TryFindSessionByToken_WithUnknownToken_RejectsRequest(string token)
        {
            SessionRegistry registry = new SessionRegistry();

            bool wasSessionFound = registry.TryFindSessionByToken(token, out PlayerSession session);

            Assert.False(wasSessionFound);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void EndSession_WithUnknownToken_RejectsRequest(string token)
        {
            SessionRegistry registry = new SessionRegistry();

            bool wasSessionEnded = registry.EndSession(token, out SessionEnd sessionEnd);

            Assert.False(wasSessionEnded);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void CreateRoom_WithUnknownToken_RejectsRequest(string token)
        {
            SessionRegistry registry = new SessionRegistry();
            SessionChannelCaller caller = new SessionChannelCaller(token, LobbyChannelId);

            LobbyMembershipChange wasSessionEnded = registry.CreateRoom(caller, null);

            Assert.Equal(LobbyChangeStatus.InvalidSession, wasSessionEnded.Status);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void LeaveRoom_WithUnknownToken_RejectsRequest(string token)
        {
            SessionRegistry registry = new SessionRegistry();

            LobbyMembershipChange wasSessionEnded = registry.LeaveRoom(token, out _);

            Assert.Equal(LobbyChangeStatus.InvalidSession, wasSessionEnded.Status);
        }

        [Theory]
        [InlineData(ValidationRules.NoUserId, PlayerNickname)]
        [InlineData(1, " ")]
        public void TryStartRegisteredSession_WithInvalidIdentity_RejectsWithoutOutputs(int userId, string nickname)
        {
            SessionRegistry registry = new SessionRegistry();
            PlayerSession invalid = PlayerSession.CreateRegistered(userId, nickname);

            Assert.False(registry.TryStartRegisteredSession(invalid, out string token, out SessionEnd replaced));
            Assert.Null(token);
            Assert.Null(replaced);
        }

        [Fact]
        public void TryStartRegisteredSession_WithNullSession_RejectsWithoutOutputs()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.False(registry.TryStartRegisteredSession(null, out string token, out SessionEnd replaced));
            Assert.Null(token);
            Assert.Null(replaced);
        }

        [Fact]
        public void StartSession_WithNewAccount_CreatesSession()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));

            bool wasSessionFound = registry.TryFindSessionByToken(token, out PlayerSession session);

            Assert.True(wasSessionFound);
            Assert.Null(replacedSession);
            Assert.False(string.IsNullOrWhiteSpace(token));
            Assert.NotNull(session);
            Assert.Equal(PlayerNickname, session.Nickname);
        }

        [Fact]
        public void StartSession_WithRepeatedAccount_InvalidatesPreviousToken()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out _, out replacedSession));

            bool wasSessionFound = registry.TryFindSessionByToken(token, out PlayerSession session);

            Assert.False(wasSessionFound);
        }

        [Fact]
        public void EndSession_WithCurrentToken_RemovesSession()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            registry.EndSession(token, out SessionEnd endedSession);

            bool wasSessionFound = registry.TryFindSessionByToken(token, out PlayerSession session);

            Assert.False(wasSessionFound);
        }

        [Theory]
        [InlineData("AVATAR_LION", "AVATAR_LION")]
        [InlineData(null, AvatarCatalog.DefaultAvatarKey)]
        [InlineData("AVATAR_UNKNOWN", AvatarCatalog.DefaultAvatarKey)]
        public void CreateRoom_WithSession_AddsCreatorAndAvatar(string storedAvatarKey, string expectedAvatarKey)
        {
            const int PlayerUserId = 1;
            SessionRegistry registry = new SessionRegistry();
            PlayerSession session = PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname, storedAvatarKey);
            Assert.True(registry.TryStartRegisteredSession(
                session,
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(token, LobbyChannelId);

            LobbyMembershipChange change = registry.CreateRoom(caller, null);
            LobbyRoom room = LobbyRoomHelper.ConvertToLobbyRoom(change.Room);

            LobbyPlayer player = Assert.Single(room.Players);
            Assert.Equal(PlayerUserId, player.UserId);
            Assert.Equal(expectedAvatarKey, player.AvatarKey);
        }

        [Fact]
        public void TryUpdateProfile_WithSavedProfile_PropagatesAvatarToRoom()
        {
            const int PlayerUserId = 1;
            const string UpdatedAvatarKey = "AVATAR_ROCKET";
            const string UpdatedNickname = "Updated";
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(token, LobbyChannelId);

            bool wasUpdated = registry.TryUpdateProfile(token, UpdatedNickname, UpdatedAvatarKey);
            LobbyMembershipChange change = registry.CreateRoom(caller, null);
            LobbyRoom room = LobbyRoomHelper.ConvertToLobbyRoom(change.Room);

            Assert.True(wasUpdated);
            LobbyPlayer player = Assert.Single(room.Players);
            Assert.Equal(UpdatedNickname, player.Nickname);
            Assert.Equal(UpdatedAvatarKey, player.AvatarKey);
        }

        [Fact]
        public void TryUpdateProfile_WithUnknownToken_DoesNotChangeActiveSession()
        {
            const int PlayerUserId = 1;
            const string UnknownToken = "unknown";
            const string UpdatedNickname = "Updated";
            const string UpdatedAvatarKey = "AVATAR_ROCKET";
            SessionRegistry registry = new SessionRegistry();
            PlayerSession session = PlayerSession.CreateRegistered(PlayerUserId, PlayerNickname);
            Assert.True(registry.TryStartRegisteredSession(
                session,
                out _, out SessionEnd replacedSession));

            bool wasUpdated = registry.TryUpdateProfile(UnknownToken, UpdatedNickname, UpdatedAvatarKey);

            Assert.False(wasUpdated);
            Assert.Equal(PlayerNickname, session.Nickname);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, session.AvatarKey);
        }

        [Fact]
        public void StartGuestSession_WithAvailableGuestNumber_UsesDefaultAvatar()
        {
            SessionRegistry registry = new SessionRegistry();

            GuestSessionStart guestStart = registry.StartGuestSession();

            Assert.True(guestStart.IsStarted);
            Assert.True(registry.TryFindSessionByToken(guestStart.SessionToken, out PlayerSession session));
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, session.AvatarKey);
        }

        [Fact]
        public void CreateRoom_WithExistingMembership_RejectsSecondRoom()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller firstCaller = new SessionChannelCaller(token, LobbyChannelId);
            SessionChannelCaller secondCaller = new SessionChannelCaller(token, SecondChannelId);
            registry.CreateRoom(firstCaller, null);

            LobbyMembershipChange change = registry.CreateRoom(secondCaller, null);

            Assert.Equal(LobbyChangeStatus.AlreadyInRoom, change.Status);
        }

        [Fact]
        public void LeaveRoom_WithLastPlayer_DeletesRoom()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(token, LobbyChannelId);
            registry.CreateRoom(caller, null);

            LobbyMembershipChange change = registry.LeaveRoom(token, out _);

            Assert.Null(change.Room);
        }

        [Fact]
        public void LeaveRoom_WithNoMembership_ReturnsNotInRoom()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));

            LobbyMembershipChange change = registry.LeaveRoom(token, out _);

            Assert.Equal(LobbyChangeStatus.NotInRoom, change.Status);
        }

        [Fact]
        public void EnterRoom_WithoutAuthorization_RejectsEntry()
        {
            SessionRegistry registry = new SessionRegistry();
            registry.ConfigureBlockPolicy(new BlockPolicy(new NoBlocksRepository()));
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));
            SessionChannelCaller caller = new SessionChannelCaller(token, LobbyChannelId);

            LobbyMembershipChange change = registry.EnterRoom(caller, 1, null);

            Assert.Equal(LobbyChangeStatus.NotAuthorized, change.Status);
        }

        [Fact]
        public void SubscribeFriendsChannel_WithNullFriendList_ThrowsNullReference()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, PlayerNickname),
                out string token, out SessionEnd replacedSession));

            void SubscribeWithNullFriendIds()
            {
                registry.SubscribeFriendsChannel(
                    new SessionChannelCaller(token, FriendsChannelId), null, null);
            }

            Assert.Throws<NullReferenceException>(SubscribeWithNullFriendIds);
        }

        [Fact]
        public void EnterRoom_WithAuthorization_AddsPlayer()
        {
            LobbyScenario lobby = new LobbyScenario();
            string token = lobby.Authorize(SecondUserId);
            SessionChannelCaller caller = new SessionChannelCaller(token, GuestChannelId);

            LobbyMembershipChange change = lobby.Registry.EnterRoom(caller, lobby.RoomId, null);

            Assert.Equal(ExpectedRoomPlayerCount, change.Room.Players.Count);
        }

        [Fact]
        public void EnterRoom_AfterAuthorizationConsumed_RejectsReentry()
        {
            LobbyScenario lobby = new LobbyScenario();
            string token = lobby.Authorize(SecondUserId);
            SessionChannelCaller caller = new SessionChannelCaller(token, GuestChannelId);
            lobby.Registry.EnterRoom(caller, lobby.RoomId, null);
            lobby.Registry.LeaveRoom(token, out _);

            LobbyMembershipChange change = lobby.Registry.EnterRoom(caller, lobby.RoomId, null);

            Assert.Equal(LobbyChangeStatus.NotAuthorized, change.Status);
        }

        [Fact]
        public void EnterRoom_WithSixPlayers_RejectsSeventh()
        {
            LobbyScenario lobby = new LobbyScenario();
            string token = lobby.Authorize(SeventhUserId);
            SessionChannelCaller caller = new SessionChannelCaller(token, SeventhChannelId);
            lobby.FillRoom();

            LobbyMembershipChange change = lobby.Registry.EnterRoom(caller, lobby.RoomId, null);

            Assert.Equal(LobbyChangeStatus.RoomFull, change.Status);
        }

        [Fact]
        public void LeaveRoom_WhenCreatorLeaves_KeepsOtherPlayer()
        {
            LobbyScenario lobby = new LobbyScenario();
            string token = lobby.Authorize(SecondUserId);
            SessionChannelCaller caller = new SessionChannelCaller(token, GuestChannelId);
            lobby.Registry.EnterRoom(caller, lobby.RoomId, null);

            LobbyMembershipChange change = lobby.Registry.LeaveRoom(lobby.CreatorToken, out _);

            Assert.Single(change.Room.Players);
        }
    }
}