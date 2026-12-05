using Xunit;

using TLMG.Domain.Constants;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class GuestFriendshipAvatarTests
    {
        private const int RegisteredUserId = 1;
        private const string RegisteredNickname = "RegisteredPlayer";
        private const string UpdatedNickname = "UpdatedPlayer";
        private const string InitialAvatarKey = "AVATAR_TIGER";
        private const string UpdatedAvatarKey = "AVATAR_FROG";

        private readonly SessionRegistry _registry;
        private readonly string _registeredToken;
        private readonly GuestSessionStart _guestSession;

        public GuestFriendshipAvatarTests()
        {
            ManualUtcClock clock = new ManualUtcClock();
            _registry = new SessionRegistry(clock.ReadUtcNow);
            PlayerSession registeredSession = PlayerSession.CreateRegistered(
                RegisteredUserId, RegisteredNickname, InitialAvatarKey);
            SessionEnd replacedSession;
            Assert.True(_registry.TryStartRegisteredSession(
                registeredSession,
                out string registeredToken, out replacedSession));
            _registeredToken = registeredToken;
            _guestSession = _registry.StartGuestSession();
        }

        [Fact]
        public void CreateGuestFriendRequest_WithRegisteredSender_PreservesBothAvatars()
        {
            GuestFriendshipChange friendshipChange = _registry.CreateGuestFriendRequest(
                RegisteredUserId, _guestSession.UserId);

            Assert.Equal(GuestFriendshipChangeStatus.Applied, friendshipChange.Status);
            Assert.Equal(InitialAvatarKey, friendshipChange.Friendship.SenderAvatarKey);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, friendshipChange.Friendship.ReceiverAvatarKey);
        }

        [Fact]
        public void FindGuestFriendships_AfterProfileChange_ReturnsCurrentIdentityWithoutChangingPreviousSnapshot()
        {
            GuestFriendshipChange friendshipChange = _registry.CreateGuestFriendRequest(
                RegisteredUserId, _guestSession.UserId);
            GuestFriendship previousSnapshot = Assert.Single(_registry.FindGuestFriendships(_guestSession.UserId));

            bool wasUpdated = _registry.TryUpdateProfile(_registeredToken, UpdatedNickname, UpdatedAvatarKey);
            GuestFriendship currentSnapshot = Assert.Single(_registry.FindGuestFriendships(_guestSession.UserId));

            Assert.Equal(GuestFriendshipChangeStatus.Applied, friendshipChange.Status);
            Assert.True(wasUpdated);
            Assert.Equal(UpdatedNickname, currentSnapshot.SenderNickname);
            Assert.Equal(UpdatedAvatarKey, currentSnapshot.SenderAvatarKey);
            Assert.Equal(InitialAvatarKey, previousSnapshot.SenderAvatarKey);
            Assert.NotSame(previousSnapshot, currentSnapshot);
        }

        [Fact]
        public void AnswerGuestFriendRequest_AfterProfileChange_PreservesUpdatedAvatar()
        {
            GuestFriendshipChange pendingChange = _registry.CreateGuestFriendRequest(
                RegisteredUserId, _guestSession.UserId);
            bool wasUpdated = _registry.TryUpdateProfile(_registeredToken, UpdatedNickname, UpdatedAvatarKey);

            GuestFriendshipChange acceptedChange = _registry.AnswerGuestFriendRequest(
                pendingChange.Friendship.FriendshipId, _guestSession.UserId, true);
            GuestFriendship acceptedFriendship = Assert.Single(_registry.FindGuestFriendships(_guestSession.UserId));

            Assert.True(wasUpdated);
            Assert.Equal(GuestFriendshipChangeStatus.Applied, acceptedChange.Status);
            Assert.Equal(GuestFriendshipState.Accepted, acceptedFriendship.State);
            Assert.Equal(UpdatedAvatarKey, acceptedChange.Friendship.SenderAvatarKey);
            Assert.Equal(UpdatedAvatarKey, acceptedFriendship.SenderAvatarKey);
            Assert.Equal(AvatarCatalog.DefaultAvatarKey, acceptedFriendship.ReceiverAvatarKey);
        }

        [Fact]
        public void AnswerGuestFriendRequest_WithSenderAsReceiver_LeavesFriendshipPending()
        {
            GuestFriendshipChange pendingChange = _registry.CreateGuestFriendRequest(
                RegisteredUserId, _guestSession.UserId);

            GuestFriendshipChange rejectedChange = _registry.AnswerGuestFriendRequest(
                pendingChange.Friendship.FriendshipId, RegisteredUserId, true);
            GuestFriendship pendingFriendship = Assert.Single(_registry.FindGuestFriendships(_guestSession.UserId));

            Assert.Equal(GuestFriendshipChangeStatus.NotValid, rejectedChange.Status);
            Assert.Equal(GuestFriendshipState.Pending, pendingFriendship.State);
            Assert.Equal(InitialAvatarKey, pendingFriendship.SenderAvatarKey);
        }
    }
}