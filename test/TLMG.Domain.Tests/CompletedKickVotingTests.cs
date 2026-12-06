using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Domain.Repositories;

namespace TLMG.Domain.Tests
{
    public class CompletedKickVotingTests
    {
        private const int TargetUserId = 1;
        private const int FirstVoterUserId = 2;
        private const int SecondVoterUserId = 3;
        private const int ThirdVoterUserId = 4;
        private const int FourthVoterUserId = 5;
        private const int FifthVoterUserId = 6;
        private const int SixthVoterUserId = 7;
        private const int InvalidUserId = 0;
        private const int MaximumVoterCount = 5;
        private const int ExpectedVoterCount = 2;

        private static readonly Guid _votingId = new Guid("11111111-1111-1111-1111-111111111111");
        private static readonly Guid _roomScopeId = new Guid("22222222-2222-2222-2222-222222222222");
        private static readonly Guid _matchId = new Guid("33333333-3333-3333-3333-333333333333");
        private static readonly Guid _targetGuestId = new Guid("44444444-4444-4444-4444-444444444444");
        private static readonly Guid _voterGuestId = new Guid("55555555-5555-5555-5555-555555555555");
        private static readonly DateTime _completedAtUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Constructor_WithRegisteredAndGuestVoters_IsValidAndCopiesVoters()
        {
            List<KickParticipantIdentity> voters = new List<KickParticipantIdentity>
            {
                CreateRegistered(FirstVoterUserId),
                CreateGuest(_voterGuestId)
            };

            CompletedKickVoting voting = new CompletedKickVoting(_votingId, _roomScopeId, _matchId,
                _completedAtUtc, CreateRegistered(TargetUserId), voters);
            voters.Add(CreateRegistered(SecondVoterUserId));

            Assert.True(voting.IsValid);
            Assert.Equal(ExpectedVoterCount, voting.Voters.Count);
            Assert.Same(voters[0], voting.Voters[0]);
            Assert.Same(voters[1], voting.Voters[1]);
            Assert.IsAssignableFrom<IReadOnlyList<KickParticipantIdentity>>(voting.Voters);
            Assert.False(voting.Voters is List<KickParticipantIdentity>);
        }

        [Fact]
        public void Constructor_WithoutMatchAndMaximumVoterCount_IsValid()
        {
            KickParticipantIdentity[] voters =
            {
                CreateRegistered(FirstVoterUserId),
                CreateRegistered(SecondVoterUserId),
                CreateRegistered(ThirdVoterUserId),
                CreateRegistered(FourthVoterUserId),
                CreateRegistered(FifthVoterUserId)
            };

            CompletedKickVoting voting = new CompletedKickVoting(_votingId, _roomScopeId, null,
                _completedAtUtc, CreateGuest(_targetGuestId), voters);

            Assert.True(voting.IsValid);
            Assert.Equal(MaximumVoterCount, voting.Voters.Count);
        }

        [Fact]
        public void Constructor_WithDuplicatedRegisteredVoter_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new[] { CreateRegistered(FirstVoterUserId), CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithRegisteredVoterEqualToTarget_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new[] { CreateRegistered(FirstVoterUserId), CreateRegistered(TargetUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithGuestVoterEqualToGuestTarget_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateGuest(_targetGuestId),
                new[] { CreateRegistered(FirstVoterUserId), CreateGuest(_targetGuestId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithRepeatedGuestVoter_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new[] { CreateGuest(_voterGuestId), CreateGuest(_voterGuestId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithNullVoter_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new[] { CreateRegistered(FirstVoterUserId), null });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithInvalidVoterIdentity_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new[] { CreateRegistered(InvalidUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithNullVoters_IsInvalidAndExposesEmptyVoters()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId), null);

            Assert.False(voting.IsValid);
            Assert.NotNull(voting.Voters);
            Assert.Empty(voting.Voters);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void Constructor_WithNonUtcCompletionDate_IsInvalid(DateTimeKind kind)
        {
            DateTime completedAt = DateTime.SpecifyKind(_completedAtUtc, kind);

            CompletedKickVoting voting = new CompletedKickVoting(_votingId, _roomScopeId, _matchId,
                completedAt, CreateRegistered(TargetUserId), new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithEmptyVotingId_IsInvalid()
        {
            CompletedKickVoting voting = new CompletedKickVoting(Guid.Empty, _roomScopeId, _matchId,
                _completedAtUtc, CreateRegistered(TargetUserId), new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithEmptyRoomScopeId_IsInvalid()
        {
            CompletedKickVoting voting = new CompletedKickVoting(_votingId, Guid.Empty, _matchId,
                _completedAtUtc, CreateRegistered(TargetUserId), new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithEmptyMatchId_IsInvalid()
        {
            CompletedKickVoting voting = new CompletedKickVoting(_votingId, _roomScopeId, Guid.Empty,
                _completedAtUtc, CreateRegistered(TargetUserId), new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithoutVoters_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(CreateRegistered(TargetUserId),
                new KickParticipantIdentity[0]);

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithMoreVotersThanAllowed_IsInvalid()
        {
            KickParticipantIdentity[] voters =
            {
                CreateRegistered(FirstVoterUserId),
                CreateRegistered(SecondVoterUserId),
                CreateRegistered(ThirdVoterUserId),
                CreateRegistered(FourthVoterUserId),
                CreateRegistered(FifthVoterUserId),
                CreateRegistered(SixthVoterUserId)
            };

            CompletedKickVoting voting = CreateVoting(CreateGuest(_targetGuestId), voters);

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithNullTarget_IsInvalidWithoutValidatingVoters()
        {
            CompletedKickVoting voting = CreateVoting(null, new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
            Assert.Null(voting.Target);
        }

        [Fact]
        public void Constructor_WithTargetWithoutIdentity_IsInvalidWithoutValidatingVoters()
        {
            CompletedKickVoting voting = CreateVoting(new KickParticipantIdentity(null, null),
                new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        [Fact]
        public void Constructor_WithTargetHavingBothIdentities_IsInvalid()
        {
            CompletedKickVoting voting = CreateVoting(new KickParticipantIdentity(TargetUserId, _targetGuestId),
                new[] { CreateRegistered(FirstVoterUserId) });

            Assert.False(voting.IsValid);
        }

        private static CompletedKickVoting CreateVoting(KickParticipantIdentity target,
            IReadOnlyList<KickParticipantIdentity> voters)
        {
            CompletedKickVoting voting = new CompletedKickVoting(_votingId, _roomScopeId, _matchId,
                _completedAtUtc, target, voters);

            return voting;
        }

        private static KickParticipantIdentity CreateRegistered(int userId)
        {
            return new KickParticipantIdentity(userId, null);
        }

        private static KickParticipantIdentity CreateGuest(Guid guestSessionId)
        {
            return new KickParticipantIdentity(null, guestSessionId);
        }
    }
}
