using System.Collections.Generic;

using log4net;

using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.Services.Moderation
{
    public sealed class BlockPolicy
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(BlockPolicy));

        private readonly IBlockRepository _blockRepository;

        public BlockPolicy(IBlockRepository blockRepository)
        {
            _blockRepository = blockRepository;
        }

        internal object SynchronizationRoot { get; } = new object();

        internal BlockListLookup FindBlocks(int userId)
        {
            BlockListLookup blocks = new BlockListLookup();

            if (GuestIdentity.IsGuestUserId(userId))
            {
                blocks.WasLookupSuccessful = true;
            }
            else if (userId > ValidationRules.NoUserId)
            {
                BlockListLookup storedBlocks = _blockRepository.FindBlocksInvolvingUser(userId);

                if (storedBlocks == null)
                {
                    _log.ErrorFormat("La consulta de bloqueos no devolvió un resultado para el jugador {0}.", userId);
                }
                else if (storedBlocks.WasLookupSuccessful)
                {
                    if (storedBlocks.Relationships != null && AreValidRelationships(storedBlocks, userId))
                    {
                        blocks = storedBlocks;
                    }
                    else
                    {
                        _log.ErrorFormat("La consulta de bloqueos devolvió relaciones inválidas para el jugador {0}.",
                            userId);
                    }
                }
            }

            return blocks;
        }

        internal static bool CanInteract(BlockListLookup blocks, int actorUserId, int targetUserId)
        {
            bool canInteract = blocks.WasLookupSuccessful
                && !HasOwnedBlock(blocks, targetUserId, actorUserId);

            return canInteract;
        }

        internal static bool CanShareRoom(BlockListLookup blocks, int otherUserId)
        {
            bool canShareRoom = blocks.WasLookupSuccessful;

            for (int relationshipIndex = 0;
                canShareRoom && relationshipIndex < blocks.Relationships.Count;
                relationshipIndex++)
            {
                BlockRelationship relationship = blocks.Relationships[relationshipIndex];
                canShareRoom = relationship.BlockerUserId != otherUserId
                    && relationship.BlockedUserId != otherUserId;
            }

            return canShareRoom;
        }

        private static bool HasOwnedBlock(BlockListLookup blocks, int ownerUserId, int targetUserId)
        {
            bool hasBlock = false;

            for (int relationshipIndex = 0;
                !hasBlock && relationshipIndex < blocks.Relationships.Count;
                relationshipIndex++)
            {
                BlockRelationship relationship = blocks.Relationships[relationshipIndex];
                hasBlock = relationship.BlockerUserId == ownerUserId
                    && relationship.BlockedUserId == targetUserId;
            }

            return hasBlock;
        }

        internal static IReadOnlyList<AcceptedFriend> FilterVisibleFriends(
            BlockListLookup blocks, int ownerUserId, IEnumerable<AcceptedFriend> friends)
        {
            List<AcceptedFriend> visibleFriends = new List<AcceptedFriend>();

            if (blocks.WasLookupSuccessful)
            {
                foreach (AcceptedFriend friend in friends)
                {
                    if (!HasOwnedBlock(blocks, ownerUserId, friend.UserId))
                    {
                        visibleFriends.Add(friend);
                    }
                }
            }

            return visibleFriends;
        }

        private static bool AreValidRelationships(BlockListLookup blocks, int userId)
        {
            bool hasValidRelationships = true;

            for (int relationshipIndex = 0;
                hasValidRelationships && relationshipIndex < blocks.Relationships.Count;
                relationshipIndex++)
            {
                BlockRelationship relationship = blocks.Relationships[relationshipIndex];
                hasValidRelationships = relationship != null
                    && HasDistinctRegisteredUsers(relationship)
                    && IsRelationshipOfUser(relationship, userId);
            }

            return hasValidRelationships;
        }

        private static bool HasDistinctRegisteredUsers(BlockRelationship relationship)
        {
            return AreRegisteredUsers(relationship) && relationship.BlockerUserId != relationship.BlockedUserId;
        }

        private static bool AreRegisteredUsers(BlockRelationship relationship)
        {
            return relationship.BlockerUserId > ValidationRules.NoUserId
                && relationship.BlockedUserId > ValidationRules.NoUserId;
        }

        private static bool IsRelationshipOfUser(BlockRelationship relationship, int userId)
        {
            return relationship.BlockerUserId == userId || relationship.BlockedUserId == userId;
        }
    }
}