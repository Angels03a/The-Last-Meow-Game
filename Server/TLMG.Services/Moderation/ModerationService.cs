using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Sessions;

namespace TLMG.Services.Moderation
{
    public sealed class ModerationService
    {
        private const string InvalidTargetErrorKey = "Moderation_InvalidTargetError";
        private const string UserNotFoundErrorKey = "Moderation_UserNotFoundError";

        private readonly IBlockRepository _blockRepository;
        private readonly ISessionAuthorizer _sessionAuthorizer;
        private readonly BlockPolicy _blockPolicy;

        public ModerationService(IBlockRepository blockRepository, ISessionAuthorizer sessionAuthorizer,
            BlockPolicy blockPolicy)
        {
            _blockRepository = blockRepository;
            _sessionAuthorizer = sessionAuthorizer;
            _blockPolicy = blockPolicy;
        }

        public OperationResult BlockPlayer(string sessionToken, int targetUserId)
        {
            OperationResult operationBlockPlayer = ChangeBlock(sessionToken, targetUserId, true);

            return operationBlockPlayer;
        }

        public OperationResult UnblockPlayer(string sessionToken, int targetUserId)
        {
            OperationResult operationUnblockPlayer = ChangeBlock(sessionToken, targetUserId, false);

            return operationUnblockPlayer;
        }

        public BlockedPlayerList GetBlockedPlayers(string sessionToken)
        {
            BlockedPlayerList blockedPlayers = new BlockedPlayerList
            {
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            lock (_blockPolicy.SynchronizationRoot)
            {
                SessionAuthorization sessionAuthorization = _sessionAuthorizer.Authorize(
                    sessionToken, SystemPermission.ManageBlocks);

                if (sessionAuthorization.Status != AuthorizationStatus.Granted)
                {
                    blockedPlayers.ErrorKey = sessionAuthorization.ErrorKey;
                }
                else if (sessionAuthorization.UserId <= ValidationRules.NoUserId)
                {
                    blockedPlayers.ErrorKey = ErrorKeys.Common.InvalidSession;
                }
                else
                {
                    BlockListLookup blocks = _blockPolicy.FindBlocks(sessionAuthorization.UserId);

                    if (blocks.WasLookupSuccessful
                        && TryFillBlockedPlayers(blocks, sessionAuthorization.UserId, blockedPlayers))
                    {
                        blockedPlayers.IsSuccess = true;
                        blockedPlayers.ErrorKey = string.Empty;
                    }
                    else
                    {
                        blockedPlayers.Players.Clear();
                    }
                }
            }

            return blockedPlayers;
        }

        private OperationResult ChangeBlock(string sessionToken, int targetUserId, bool isBlockRequested)
        {
            OperationResult operationChangeBlock = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };

            lock (_blockPolicy.SynchronizationRoot)
            {
                SessionAuthorization sessionAuthorization = _sessionAuthorizer.Authorize(
                    sessionToken, SystemPermission.ManageBlocks);

                if (sessionAuthorization.Status != AuthorizationStatus.Granted)
                {
                    operationChangeBlock.ErrorKey = sessionAuthorization.ErrorKey;
                }
                else if (sessionAuthorization.UserId <= ValidationRules.NoUserId)
                {
                    operationChangeBlock.ErrorKey = ErrorKeys.Common.InvalidSession;
                }
                else if (targetUserId <= ValidationRules.NoUserId || targetUserId == sessionAuthorization.UserId)
                {
                    operationChangeBlock.ErrorKey = InvalidTargetErrorKey;
                }
                else
                {
                    BlockWriteStatus blockStatus;

                    if (isBlockRequested)
                    {
                        blockStatus = _blockRepository.BlockPlayer(sessionAuthorization.UserId, targetUserId);
                    }
                    else
                    {
                        blockStatus = _blockRepository.UnblockPlayer(sessionAuthorization.UserId, targetUserId);
                    }
                    operationChangeBlock = CreateBlockOperation(blockStatus, isBlockRequested);
                }
            }

            return operationChangeBlock;
        }

        private static OperationResult CreateBlockOperation(BlockWriteStatus blockStatus, bool isBlockRequested)
        {
            bool isSuccess;

            if (isBlockRequested)
            {
                isSuccess = blockStatus == BlockWriteStatus.Blocked || blockStatus == BlockWriteStatus.AlreadyBlocked;
            }
            else
            {
                isSuccess = blockStatus == BlockWriteStatus.Unblocked || blockStatus == BlockWriteStatus.NotBlocked;
            }
            OperationResult operationBlock = new OperationResult
            {
                IsSuccess = isSuccess,
                ErrorKey = ErrorKeys.Common.Unexpected
            };

            if (isSuccess)
            {
                operationBlock.ErrorKey = string.Empty;
            }
            else if (blockStatus == BlockWriteStatus.InvalidTarget)
            {
                operationBlock.ErrorKey = InvalidTargetErrorKey;
            }
            else if (blockStatus == BlockWriteStatus.UserNotFound)
            {
                operationBlock.ErrorKey = UserNotFoundErrorKey;
            }

            return operationBlock;
        }

        private static bool TryFillBlockedPlayers(
            BlockListLookup blockListLookup, int userId, BlockedPlayerList blockedPlayerList)
        {
            bool isValid = true;

            for (int relationshipIndex = 0;
                isValid && relationshipIndex < blockListLookup.Relationships.Count;
                relationshipIndex++)
            {
                BlockRelationship relationship = blockListLookup.Relationships[relationshipIndex];

                if (relationship.BlockerUserId == userId)
                {
                    isValid = !string.IsNullOrWhiteSpace(relationship.BlockedNickname);

                    if (isValid)
                    {
                        blockedPlayerList.Players.Add(new BlockedPlayer
                        {
                            UserId = relationship.BlockedUserId,
                            Nickname = relationship.BlockedNickname,
                            AvatarKey = AvatarCatalog.NormalizeKey(relationship.BlockedAvatarKey)
                        });
                    }
                }
            }

            return isValid;
        }
    }
}