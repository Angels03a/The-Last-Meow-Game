using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal sealed class RegisteredFriendshipService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(RegisteredFriendshipService));

        private readonly IFriendshipRepository _friendshipRepository;
        private readonly BlockPolicy _blockPolicy;
        private readonly FriendshipNotifications _friendshipNotifications;

        internal RegisteredFriendshipService(IFriendshipRepository friendshipRepository, BlockPolicy blockPolicy,
            FriendshipNotifications friendshipNotifications)
        {
            _friendshipRepository = friendshipRepository;
            _blockPolicy = blockPolicy;
            _friendshipNotifications = friendshipNotifications;
        }

        internal ResultWithNotification<FriendRequestConfirmation> SendFriendRequest(PlayerSession senderSession,
            string nickname)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;
            FriendCandidateLookup friendCandidate = _friendshipRepository.FindFriendCandidateByNickname(nickname);
            bool wasFound = friendCandidate != null && friendCandidate.Status == FriendLookupStatus.Found;
            bool wasMissing = friendCandidate != null && friendCandidate.Status == FriendLookupStatus.NotFound;

            if (!wasFound && !wasMissing)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
                _log.WarnFormat("Se rechazó la solicitud de amistad del jugador {0}: fallo de datos.",
                    senderSession.UserId);
            }
            else if (wasMissing)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.UserNotFound);
                _log.WarnFormat("Se rechazó la solicitud de amistad del jugador {0}: el nickname no existe.",
                    senderSession.UserId);
            }
            else if (friendCandidate.UserId <= ValidationRules.NoUserId
                || string.IsNullOrWhiteSpace(friendCandidate.Nickname))
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
            }
            else if (friendCandidate.UserId == senderSession.UserId)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.CannotRequestSelf);
                _log.WarnFormat("Se rechazó la solicitud del jugador {0} a sí mismo.", senderSession.UserId);
            }
            else
            {
                requestDelivery = ApplyPairRules(senderSession, friendCandidate);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> ApplyPairRules(PlayerSession senderSession,
            FriendCandidateLookup friendCandidate)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;

            lock (_blockPolicy.SynchronizationRoot)
            {
                BlockListLookup blocks = _blockPolicy.FindBlocks(senderSession.UserId);

                if (!blocks.WasLookupSuccessful)
                {
                    requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
                }
                else if (BlockPolicy.CanInteract(blocks, senderSession.UserId, friendCandidate.UserId))
                {
                    requestDelivery = ApplyUnblockedPairRules(senderSession, friendCandidate);
                }
                else
                {
                    requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.RequestNotValid);
                }
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> ApplyUnblockedPairRules(PlayerSession senderSession,
            FriendCandidateLookup friendCandidate)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;
            FriendshipRecordLookup friendshipLookup = _friendshipRepository.FindFriendshipRecord(
                senderSession.UserId, friendCandidate.UserId);
            bool wasMissing = friendshipLookup != null && friendshipLookup.Status == FriendLookupStatus.NotFound;
            bool wasFound = friendshipLookup != null && friendshipLookup.Status == FriendLookupStatus.Found
                && friendshipLookup.Record != null;

            if (!wasMissing && !wasFound)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
                _log.WarnFormat("Se rechazó la solicitud de amistad del jugador {0}: fallo de datos.",
                    senderSession.UserId);
            }
            else if (wasMissing)
            {
                FriendshipWriteResult friendshipWrite = _friendshipRepository.CreateFriendRequest(
                    senderSession.UserId, friendCandidate.UserId);

                if (friendshipWrite != null)
                {
                    requestDelivery = CompletePendingRequest(senderSession, friendCandidate, friendshipWrite);
                }
                else
                {
                    requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
                }
            }
            else
            {
                requestDelivery = ApplyExistingRecordRules(senderSession, friendCandidate, friendshipLookup.Record);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> ApplyExistingRecordRules(PlayerSession senderSession,
            FriendCandidateLookup friendCandidate, FriendshipRecord friendshipRecord)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;

            if (friendshipRecord.State == FriendshipState.Accepted)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.AlreadyFriends);
                _log.WarnFormat("Se rechazó la solicitud del jugador {0}: ya son amigos.", senderSession.UserId);
            }
            else if (friendshipRecord.State == FriendshipState.Pending
                && friendshipRecord.SenderUserId == senderSession.UserId)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.RequestAlreadySent);
                _log.WarnFormat("Se rechazó la solicitud del jugador {0}: ya había enviado una solicitud.",
                    senderSession.UserId);
            }
            else if (friendshipRecord.State == FriendshipState.Pending)
            {
                requestDelivery = AcceptCrossedRequest(senderSession, friendCandidate, friendshipRecord);
            }
            else if (friendshipRecord.State == FriendshipState.Rejected)
            {
                FriendshipWriteStatus friendshipWriteStatus = _friendshipRepository.ReactivateFriendRequest(
                    friendshipRecord.FriendshipId, senderSession.UserId, friendCandidate.UserId);
                FriendshipWriteResult friendshipWrite = new FriendshipWriteResult
                {
                    Status = friendshipWriteStatus,
                    FriendshipId = friendshipRecord.FriendshipId
                };
                requestDelivery = CompletePendingRequest(senderSession, friendCandidate, friendshipWrite);
            }
            else
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.Unexpected);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> CompletePendingRequest(PlayerSession senderSession,
            FriendCandidateLookup friendCandidate, FriendshipWriteResult friendshipWrite)
        {
            FriendRequestConfirmation friendRequestConfirmation = new FriendRequestConfirmation();
            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            if (friendshipWrite.Status == FriendshipWriteStatus.Applied)
            {
                friendRequestConfirmation.IsSuccess = true;
                friendRequestConfirmation.ErrorKey = string.Empty;
                friendRequestConfirmation.SentFriendRequest = new FriendRequest
                {
                    FriendRequestId = friendshipWrite.FriendshipId,
                    UserId = friendCandidate.UserId,
                    Nickname = friendCandidate.Nickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(friendCandidate.AvatarKey),
                    IsIncoming = false
                };
                notifications = _friendshipNotifications.CreateRequestReceivedNotifications(
                    senderSession, friendCandidate.UserId, friendshipWrite.FriendshipId);
                _log.InfoFormat("El jugador {0} envió una solicitud de amistad al jugador {1}.",
                    senderSession.UserId, friendCandidate.UserId);
            }
            else
            {
                friendRequestConfirmation.ErrorKey = FriendshipErrors.ResolveWriteErrorKey(friendshipWrite.Status);
                _log.WarnFormat("Se rechazó la solicitud de amistad del jugador {0}: {1}.",
                    senderSession.UserId, friendshipWrite.Status);
            }

            ResultWithNotification<FriendRequestConfirmation> requestDelivery =
                new ResultWithNotification<FriendRequestConfirmation>(friendRequestConfirmation, notifications);

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> AcceptCrossedRequest(PlayerSession senderSession,
            FriendCandidateLookup friendCandidate, FriendshipRecord friendshipRecord)
        {
            FriendRequestConfirmation friendRequestConfirmation = new FriendRequestConfirmation();
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            FriendshipWriteStatus friendshipWriteStatus = _friendshipRepository.AnswerFriendRequest(
                friendshipRecord.FriendshipId, senderSession.UserId, FriendshipState.Accepted);

            if (friendshipWriteStatus == FriendshipWriteStatus.Applied)
            {
                Friend newFriend = new Friend
                {
                    UserId = friendCandidate.UserId,
                    Nickname = friendCandidate.Nickname,
                    AvatarKey = friendCandidate.AvatarKey
                };
                notifications = _friendshipNotifications.CompleteFriendship(senderSession, newFriend);
                friendRequestConfirmation.IsSuccess = true;
                friendRequestConfirmation.ErrorKey = string.Empty;
                friendRequestConfirmation.NewFriend = newFriend;
                _log.InfoFormat("La solicitud cruzada entre los jugadores {0} y {1} se aceptó sola.",
                    senderSession.UserId, friendCandidate.UserId);
            }
            else
            {
                friendRequestConfirmation.ErrorKey = FriendshipErrors.ResolveWriteErrorKey(friendshipWriteStatus);
                _log.WarnFormat("Se rechazó la solicitud de amistad del jugador {0}: {1}.",
                    senderSession.UserId, friendshipWriteStatus);
            }

            ResultWithNotification<FriendRequestConfirmation> requestDelivery =
                new ResultWithNotification<FriendRequestConfirmation>(friendRequestConfirmation, notifications);

            return requestDelivery;
        }
    }
}