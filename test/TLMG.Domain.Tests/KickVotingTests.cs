using Xunit;

using TLMG.Domain.Moderation;

namespace TLMG.Domain.Tests
{
    public class KickVotingTests
    {
        private const int SecondVoterId = 2;
        private const int ExpectedRequiredVoteCount = 2;

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void RegisterVote_WhenVoterIsTargetOrOutsider_PreservesVoteCount(int voterId)
        {
            KickVoting voting = new KickVoting(3, new int[] { 1, 2, 3 });

            Assert.Equal(KickVoteStatus.InvalidVoter, voting.RegisterVote(voterId));
            Assert.Equal(0, voting.VoteCount);
            Assert.False(voting.HasConsensus);
        }

        [Fact]
        public void RegisterVote_RequiresEveryOtherParticipantExactlyOnce()
        {
            KickVoting voting = new KickVoting(3, new int[] { 1, 2, 3 });

            Assert.True(voting.IsValid);
            Assert.Equal(ExpectedRequiredVoteCount, voting.RequiredVoteCount);
            Assert.Equal(KickVoteStatus.VoteRecorded, voting.RegisterVote(SecondVoterId));
            Assert.Equal(KickVoteStatus.AlreadyVoted, voting.RegisterVote(SecondVoterId));
            Assert.False(voting.HasConsensus);
            Assert.Equal(KickVoteStatus.ConsensusReached, voting.RegisterVote(1));
            Assert.True(voting.HasConsensus);
            Assert.Equal(KickVoteStatus.VotingClosed, voting.RegisterVote(SecondVoterId));
            Assert.Equal(new int[] { 1, 2 }, voting.CopyVoterUserIds());
        }
    }
}
