using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Validators;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal sealed class FriendRequestService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendRequestService));

        private readonly IFriendsChannelRegistry _sessionRegistry;
        private readonly IFriendsSessionAccess _sessionAccess;
        private readonly RegisteredFriendshipService _registeredFriendshipService;
        private readonly FriendshipNotifications _friendshipNotifications;

        internal FriendRequestService(IFriendsChannelRegistry sessionRegistry, IFriendsSessionAccess sessionAccess,
            RegisteredFriendshipService registeredFriendshipService, FriendshipNotifications friendshipNotifications)
        {
            _sessionRegistry = sessionRegistry;
            _sessionAccess = sessionAccess;
            _registeredFriendshipService = registeredFriendshipService;
            _friendshipNotifications = friendshipNotifications;
        }

        internal ResultWithNotification<FriendRequestConfirmation> SendFriendRequest(
            string sessionToken, string friendNickname)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;
            string normalizedNickname;

            if (!FriendNicknameValidator.TryNormalizeNickname(friendNickname, out normalizedNickname))
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Friends.NicknameFormat);
                _log.Warn("Se rechazó la solicitud de amistad: nickname con formato no válido.");
            }
            else
            {
                requestDelivery = SendValidatedRequest(sessionToken, normalizedNickname);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> SendValidatedRequest(string sessionToken,
            string normalizedNickname)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;
            SessionAuthorization authorization = _sessionAccess.Authorize(
                sessionToken, SystemPermission.SendFriendRequest);
            PlayerSession playerSession;

            if (authorization.Status != AuthorizationStatus.Granted)
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(authorization.ErrorKey);
                _log.WarnFormat("Se rechazó la solicitud del jugador {0}: {1}.", authorization.UserId,
                    authorization.Status);
            }
            else if (!_sessionRegistry.TryFindSessionByToken(sessionToken, out playerSession))
            {
                requestDelivery = FriendshipErrors.RejectFriendRequest(ErrorKeys.Common.InvalidSession);
                _log.Warn("Se rechazó la solicitud de amistad: sesión no válida.");
            }
            else
            {
                requestDelivery = ApplySendFriendRequest(playerSession, normalizedNickname);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> ApplySendFriendRequest(PlayerSession senderSession,
            string nickname)
        {
            ResultWithNotification<FriendRequestConfirmation> requestDelivery;
            int guestUserId;
            string guestNickname;

            if (_sessionAccess.TryFindGuestByNickname(nickname, out guestUserId, out guestNickname))
            {
                requestDelivery = ApplyGuestFriendRequest(senderSession, guestUserId);
            }
            else
            {
                requestDelivery = _registeredFriendshipService.SendFriendRequest(senderSession, nickname);
            }

            return requestDelivery;
        }

        private ResultWithNotification<FriendRequestConfirmation> ApplyGuestFriendRequest(PlayerSession senderSession,
            int guestUserId)
        {
            FriendRequestConfirmation friendRequestConfirmation = new FriendRequestConfirmation();
            IReadOnlyList<Action> notifications = Array.Empty<Action>();
            GuestFriendshipChange guestFriendshipChange =
                _sessionAccess.CreateGuestFriendRequest(senderSession.UserId, guestUserId);

            if (guestFriendshipChange == null)
            {
                friendRequestConfirmation.ErrorKey = ErrorKeys.Common.Unexpected;
                _log.Error("No se obtuvo el resultado de la solicitud de amistad temporal.");
            }
            else if (guestFriendshipChange.Status == GuestFriendshipChangeStatus.Applied
                && guestFriendshipChange.Friendship == null)
            {
                friendRequestConfirmation.ErrorKey = ErrorKeys.Common.Unexpected;
                _log.Error("La solicitud de amistad temporal aplicada no contiene la amistad.");
            }
            else if (guestFriendshipChange.Status == GuestFriendshipChangeStatus.Applied)
            {
                GuestFriendship friendship = guestFriendshipChange.Friendship;
                friendRequestConfirmation.IsSuccess = true;
                friendRequestConfirmation.ErrorKey = string.Empty;
                friendRequestConfirmation.SentFriendRequest = new FriendRequest
                {
                    FriendRequestId = friendship.FriendshipId,
                    UserId = guestUserId,
                    Nickname = friendship.ReceiverNickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(friendship.ReceiverAvatarKey),
                    IsIncoming = false
                };
                notifications = _friendshipNotifications.CreateRequestReceivedNotifications(
                    senderSession, guestUserId, friendship.FriendshipId);
                _log.InfoFormat("El jugador {0} envió una solicitud de amistad al invitado {1}.",
                    senderSession.UserId, guestUserId);
            }
            else
            {
                friendRequestConfirmation.ErrorKey = ResolveGuestErrorKey(guestFriendshipChange);
                _log.WarnFormat("Se rechazó la solicitud de amistad temporal del jugador {0}: {1}.",
                    senderSession.UserId, guestFriendshipChange.Status);
            }

            ResultWithNotification<FriendRequestConfirmation> requestDelivery =
                new ResultWithNotification<FriendRequestConfirmation>(friendRequestConfirmation, notifications);

            return requestDelivery;
        }

        private static string ResolveGuestErrorKey(GuestFriendshipChange guestFriendshipChange)
        {
            string errorKey = ErrorKeys.Common.Unexpected;

            if (guestFriendshipChange.Status == GuestFriendshipChangeStatus.GuestNotFound)
            {
                errorKey = ErrorKeys.Friends.UserNotFound;
            }
            else if (guestFriendshipChange.Status == GuestFriendshipChangeStatus.AlreadyExists
                && guestFriendshipChange.Friendship != null)
            {
                errorKey = ErrorKeys.Friends.RequestAlreadySent;

                if (guestFriendshipChange.Friendship.State == GuestFriendshipState.Accepted)
                {
                    errorKey = ErrorKeys.Friends.AlreadyFriends;
                }
            }

            return errorKey;
        }
    }
}