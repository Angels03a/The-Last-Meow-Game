using System;

using Xunit;

using TLMG.Contracts;
using TLMG.Services.Lobby;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    internal sealed class LobbyScenario
    {
        private const int FirstFillerUserId = 2;
        private const int LastFillerUserId = 6;

        internal LobbyScenario() : this(new SessionRegistry())
        {
        }

        internal LobbyScenario(SessionRegistry registry)
        {
            Registry = registry;
            registry.ConfigureBlockPolicy(new BlockPolicy(new NoBlocksRepository()));
            MatchStart = MatchHistoryStub.CreateCoordinator(registry);
            Service = new LobbyService(registry, registry, MatchStart);
            Assert.True(Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(1, "Creator"),
                out string registeredToken, out SessionEnd replaced));
            CreatorToken = registeredToken;
            SessionChannelCaller creatorCaller = new SessionChannelCaller(
                CreatorToken, LobbyReadinessHelper.CreatorChannelId);
            LobbyMembershipChange created = Registry.CreateRoom(creatorCaller, null);
            Assert.Equal(LobbyChangeStatus.Applied, created.Status);
            RoomId = created.RoomId;
        }
        internal SessionRegistry Registry { get; }

        internal MatchStartCoordinator MatchStart { get; }

        internal LobbyService Service { get; }

        internal string CreatorToken { get; }

        internal int RoomId { get; }

        internal string Authorize(int userId)
        {
            Assert.True(Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Guest"),
                out string token, out SessionEnd replaced));
            Registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, "friends" + userId),
                null, Array.Empty<int>());
            RoomInvitationCreation invitation = Registry.CreateRoomInvitation(CreatorToken, userId);
            Assert.Equal(FriendsChangeStatus.Applied, invitation.Status);
            RoomInvitationAcceptance acceptance = Registry.AcceptRoomInvitation(token, invitation.InvitationId);
            Assert.Equal(FriendsChangeStatus.Applied, acceptance.Status);

            return token;
        }

        internal string AddPlayer(int userId, string channelId, ILobbyManagerCallback callback)
        {
            string token = Authorize(userId);
            SessionChannelCaller caller = new SessionChannelCaller(token, channelId);
            LobbyMembershipChange entry = Registry.EnterRoom(caller, RoomId, callback);
            Assert.Equal(LobbyChangeStatus.Applied, entry.Status);

            return token;
        }

        internal void FillRoom()
        {
            for (int userId = FirstFillerUserId; userId <= LastFillerUserId; userId++)
            {
                AddPlayer(userId, "lobby" + userId, null);
            }
        }
    }
}