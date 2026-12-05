using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public sealed class ModerationServiceTests
    {
        private const int OwnerUserId = 1;
        private const int BlockedUserId = 2;
        private const int IncomingBlockerUserId = 3;
        private const int InvalidUserId = 0;
        private const string OwnerNickname = "Owner";
        private const string BlockedNickname = "Other";
        private const string LionAvatarKey = "AVATAR_LION";
        private const string UnknownAvatarKey = "AVATAR_UNKNOWN";
        private const string UnknownSessionToken = "unknown";

        private readonly SessionRegistry _registry = new SessionRegistry();

        [Fact]
        public void BlockPlayer_WithUnknownSession_ReturnsInvalidSession()
        {
            NoBlocksRepository repository = new NoBlocksRepository();
            ModerationService service = new ModerationService(repository, _registry, new BlockPolicy(repository));
            string token = UnknownSessionToken;

            OperationResult result = service.BlockPlayer(token, BlockedUserId);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
        }

        [Fact]
        public void BlockPlayer_WithGuestSession_ReturnsPermissionDenied()
        {
            NoBlocksRepository repository = new NoBlocksRepository();
            ModerationService service = new ModerationService(repository, _registry, new BlockPolicy(repository));
            string token = _registry.StartGuestSession().SessionToken;

            OperationResult result = service.BlockPlayer(token, BlockedUserId);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.PermissionDenied, result.ErrorKey);
        }

        [Fact]
        public void BlockPlayer_WithInvalidRegisteredUserId_ReturnsInvalidSession()
        {
            NoBlocksRepository repository = new NoBlocksRepository();
            ModerationService service = new ModerationService(repository, _registry, new BlockPolicy(repository));
            Assert.False(_registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(InvalidUserId, OwnerNickname),
                out string token, out _));
            Assert.Null(token);

            OperationResult result = service.BlockPlayer(token, BlockedUserId);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
        }

        [Theory]
        [InlineData(LionAvatarKey, LionAvatarKey)]
        [InlineData(null, AvatarCatalog.DefaultAvatarKey)]
        [InlineData(UnknownAvatarKey, AvatarCatalog.DefaultAvatarKey)]
        public void GetBlockedPlayers_WithStoredAvatar_ReturnsOnlyOwnedBlockWithNormalizedAvatar(
            string storedAvatarKey, string expectedAvatarKey)
        {
            BlockRepository repository = new BlockRepository(storedAvatarKey);
            ModerationService service = new ModerationService(repository, _registry, new BlockPolicy(repository));
            Assert.True(_registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OwnerUserId, OwnerNickname),
                out string token, out _));

            BlockedPlayerList result = service.GetBlockedPlayers(token);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            BlockedPlayer player = Assert.Single(result.Players);
            Assert.Equal(BlockedUserId, player.UserId);
            Assert.Equal(BlockedNickname, player.Nickname);
            Assert.Equal(expectedAvatarKey, player.AvatarKey);
        }

        private sealed class BlockRepository : NoBlocksRepository
        {
            private readonly string _storedAvatarKey;

            internal BlockRepository(string storedAvatarKey)
            {
                _storedAvatarKey = storedAvatarKey;
            }

            public override BlockListLookup FindBlocksInvolvingUser(int userId)
            {
                BlockRelationship ownedBlock = new BlockRelationship
                {
                    BlockerUserId = userId,
                    BlockedUserId = BlockedUserId,
                    BlockedNickname = BlockedNickname,
                    BlockedAvatarKey = _storedAvatarKey
                };
                BlockRelationship incomingBlock = new BlockRelationship
                {
                    BlockerUserId = IncomingBlockerUserId,
                    BlockedUserId = userId,
                    BlockedNickname = OwnerNickname,
                    BlockedAvatarKey = AvatarCatalog.DefaultAvatarKey
                };
                BlockListLookup lookup = new BlockListLookup
                {
                    WasLookupSuccessful = true,
                    Relationships = new BlockRelationship[] { ownedBlock, incomingBlock }
                };

                return lookup;
            }
        }
    }
}