using Xunit;

using TLMG.Domain.Repositories;

namespace TLMG.Domain.Tests
{
    public sealed class RepositoryResultDefaultsTests
    {
        [Fact]
        public void PendingFriendRequestsLookup_WhenCreated_ReportsFailureWithEmptyList()
        {
            PendingFriendRequestsLookup lookup = new PendingFriendRequestsLookup();

            Assert.False(lookup.WasLookupSuccessful);
            Assert.Empty(lookup.Requests);
        }

        [Fact]
        public void FriendListLookup_WhenCreated_ReportsFailureWithEmptyList()
        {
            FriendListLookup lookup = new FriendListLookup();

            Assert.False(lookup.WasFriendListLookupSuccessful);
            Assert.Empty(lookup.Friends);
        }

        [Fact]
        public void PasswordHashLookup_WhenCreated_ReportsDataFailure()
        {
            PasswordHashLookup result = new PasswordHashLookup();

            Assert.Equal(CredentialsLookupStatus.DataFailure, result.Status);
        }

        [Fact]
        public void FriendshipWriteResult_WhenCreated_ReportsDataFailure()
        {
            FriendshipWriteResult result = new FriendshipWriteResult();

            Assert.Equal(FriendshipWriteStatus.DataFailure, result.Status);
        }

        [Fact]
        public void FriendCandidateLookup_WhenCreated_ReportsDataFailure()
        {
            FriendCandidateLookup result = new FriendCandidateLookup();

            Assert.Equal(FriendLookupStatus.DataFailure, result.Status);
        }

        [Fact]
        public void FriendshipRecordLookup_WhenCreated_ReportsDataFailure()
        {
            FriendshipRecordLookup result = new FriendshipRecordLookup();

            Assert.Equal(FriendLookupStatus.DataFailure, result.Status);
        }
    }
}
