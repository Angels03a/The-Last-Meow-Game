using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Repositories;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class KickVotingServiceTests
    {
        private const int SecondUserId = 2;
        private const int ThirdUserId = 3;
        private const int RoomVoterCount = 3;
        private const int MatchVoterCount = 2;
        private const int MatchPlayerCount = 3;

        [Fact]
        public void VoteToKick_AfterMembershipChange_RequiresFreshVotesAndExcludesGuest()
        {
            LobbyScenario lobby = new LobbyScenario();
            KickHistory history = new KickHistory();
            lobby.Registry.ConfigureKickHistory(history);
            KickVotingService service = new KickVotingService(lobby.Registry, lobby.MatchStart);
            GuestSessionStart guest = lobby.Registry.StartGuestSession();
            lobby.Registry.SubscribeFriendsChannel(
                new SessionChannelCaller(guest.SessionToken, "friends-guest"),
                null, Array.Empty<int>());
            RoomInvitationCreation invitation = lobby.Registry.CreateRoomInvitation(lobby.CreatorToken, guest.UserId);
            Assert.Equal(FriendsChangeStatus.Applied, invitation.Status);
            lobby.Registry.AcceptRoomInvitation(guest.SessionToken, invitation.InvitationId);
            SessionChannelCaller caller = new SessionChannelCaller(guest.SessionToken, "guest");
            LobbyCallbackStub callback = new LobbyCallbackStub();
            Assert.Equal(LobbyChangeStatus.Applied, lobby.Registry.EnterRoom(caller, lobby.RoomId, callback).Status);
            string second = lobby.AddPlayer(SecondUserId, "second", null);
            KickVote vote = new KickVote { RoomId = lobby.RoomId, TargetUserId = guest.UserId };
            Assert.True(service.VoteToKick(lobby.CreatorToken, vote).OperationResult.IsSuccess);
            string third = lobby.AddPlayer(ThirdUserId, "third", null);
            Assert.True(service.VoteToKick(second, vote).OperationResult.IsSuccess);
            Assert.True(service.VoteToKick(third, vote).OperationResult.IsSuccess);
            Assert.Empty(history.Records);

            ResultWithNotification<OperationResult> result = service.VoteToKick(lobby.CreatorToken, vote);

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(0, callback.LastExpelledRoomId);
            foreach (Action notify in result.Notifications)
            {
                notify();
            }
            Assert.Equal(lobby.RoomId, callback.LastExpelledRoomId);
            CompletedKickVoting record = Assert.Single(history.Records);
            Assert.Null(record.MatchId);
            Assert.True(record.Target.GuestSessionId.HasValue);
            Assert.Equal(RoomVoterCount, record.Voters.Count);
            Assert.Equal(FriendsChangeStatus.CannotInvite,
                lobby.Registry.CreateRoomInvitation(lobby.CreatorToken, guest.UserId).Status);
            Assert.False(service.VoteToKick(second, vote).OperationResult.IsSuccess);
            Assert.Single(history.Records);
        }

        [Fact]
        public void VoteToKick_WithTemporarilyDisconnectedVoter_RequiresTheirVoteAfterReconnect()
        {
            MatchPlayScenario match = new MatchPlayScenario(MatchPlayerCount);
            match.SubscribeAll();
            KickHistory history = new KickHistory();
            match.Registry.ConfigureKickHistory(history);
            KickVotingService service = new KickVotingService(match.Registry, match.MatchStart);
            KickVote vote = new KickVote { RoomId = match.RoomId, TargetUserId = ThirdUserId };
            match.CloseMatchChannelOf(SecondUserId);

            Assert.True(service.VoteToKick(match.TokenOf(1), vote).OperationResult.IsSuccess);
            Assert.Empty(history.Records);
            match.Subscribe(SecondUserId);
            Assert.True(service.VoteToKick(match.TokenOf(SecondUserId), vote).OperationResult.IsSuccess);

            CompletedKickVoting record = Assert.Single(history.Records);
            Assert.Equal(match.MatchId, record.MatchId);
            Assert.Equal(ThirdUserId, record.Target.UserId);
            Assert.Equal(MatchVoterCount, record.Voters.Count);
        }
        private sealed class KickHistory : IKickVotingRepository
        {
            internal List<CompletedKickVoting> Records { get; } = new List<CompletedKickVoting>();

            public KickVotingWriteStatus RecordCompletedVoting(CompletedKickVoting voting)
            {
                Records.Add(voting);
                return KickVotingWriteStatus.Recorded;
            }
        }
    }
}