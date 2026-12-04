using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal sealed class FriendRequestAnswerService
    {
        private const int NoFriendshipId = 0;

        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendRequestAnswerService));

        private readonly IFriendshipRepository _friendshipRepository;
        private readonly IFriendsChannelRegistry _sessionRegistry;
        private readonly IFriendsSessionAccess _sessionAccess;
        private readonly FriendshipNotifications _friendshipNotifications;

        internal FriendRequestAnswerService(IFriendshipRepository friendshipRepository,
            IFriendsChannelRegistry sessionRegistry, IFriendsSessionAccess sessionAccess,
            FriendshipNotifications friendshipNotifications)
        {
            _friendshipRepository = friendshipRepository;
            _sessionRegistry = sessionRegistry;
            _sessionAccess = sessionAccess;
            _friendshipNotifications = friendshipNotifications;
        }

        internal ResultWithNotification<FriendshipAcceptance> AcceptFriendRequest(string sessionToken,
            int friendRequestId)
        {
            FriendRequestAnswer friendRequestAnswer = AnswerFriendRequest(
                sessionToken, friendRequestId, FriendshipState.Accepted);
            FriendshipAcceptance acceptance = new FriendshipAcceptance { ErrorKey = friendRequestAnswer.ErrorKey };
            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            if (friendRequestAnswer.IsSuccess)
            {
                acceptance.IsSuccess = true;
                acceptance.ErrorKey = string.Empty;
                acceptance.FriendRequestId = friendRequestId;
                acceptance.NewFriend = friendRequestAnswer.NewFriend;
                notifications = friendRequestAnswer.Notifications;
            }

            ResultWithNotification<FriendshipAcceptance> acceptanceDelivery =
                new ResultWithNotification<FriendshipAcceptance>(acceptance, notifications);

            return acceptanceDelivery;
        }

        internal ResultWithNotification<FriendshipDecline> DeclineFriendRequest(string sessionToken,
            int friendRequestId)
        {
            FriendRequestAnswer friendRequestAnswer = AnswerFriendRequest(
                sessionToken, friendRequestId, FriendshipState.Rejected);
            FriendshipDecline decline = new FriendshipDecline { ErrorKey = friendRequestAnswer.ErrorKey };

            if (friendRequestAnswer.IsSuccess)
            {
                decline.IsSuccess = true;
                decline.ErrorKey = string.Empty;
                decline.FriendRequestId = friendRequestId;
            }

            ResultWithNotification<FriendshipDecline> declineDelivery =
                new ResultWithNotification<FriendshipDecline>(decline);

            return declineDelivery;
        }

        private FriendRequestAnswer AnswerFriendRequest(string sessionToken, int friendRequestId,
            FriendshipState newState)
        {
            FriendRequestAnswer friendRequestAnswer = new FriendRequestAnswer();
            SessionAuthorization authorization = _sessionAccess.Authorize(
                sessionToken, SystemPermission.RespondToFriendRequest);
            PlayerSession playerSession;

            if (authorization.Status != AuthorizationStatus.Granted)
            {
                friendRequestAnswer.ErrorKey = authorization.ErrorKey;
                _log.WarnFormat("Se rechazó responder una solicitud del jugador {0}: {1}.",
                    authorization.UserId, authorization.Status);
            }
            else if (!_sessionRegistry.TryFindSessionByToken(sessionToken, out playerSession))
            {
                friendRequestAnswer.ErrorKey = ErrorKeys.Common.InvalidSession;
                _log.Warn("Se rechazó responder una solicitud de amistad: sesión no válida.");
            }
            else
            {
                FriendRequestAnswerContext answerContext = new FriendRequestAnswerContext
                {
                    ReceiverSession = playerSession,
                    NewState = newState,
                    Answer = friendRequestAnswer
                };

                if (friendRequestId < NoFriendshipId)
                {
                    ApplyGuestAnswer(answerContext, friendRequestId);
                }
                else
                {
                    ApplyDatabaseAnswer(answerContext, friendRequestId);
                }
            }

            return friendRequestAnswer;
        }

        private void ApplyDatabaseAnswer(FriendRequestAnswerContext answerContext, int friendRequestId)
        {
            FriendshipRecordLookup friendshipLookup = _friendshipRepository.FindFriendshipRecordById(friendRequestId);
            bool wasFound = friendshipLookup != null && friendshipLookup.Status == FriendLookupStatus.Found
                && friendshipLookup.Record != null;
            bool wasMissing = friendshipLookup != null && friendshipLookup.Status == FriendLookupStatus.NotFound;

            if (!wasFound && !wasMissing)
            {
                answerContext.Answer.ErrorKey = ErrorKeys.Common.Unexpected;
                _log.WarnFormat("Se rechazó responder una solicitud del jugador {0}: fallo de datos.",
                    answerContext.ReceiverSession.UserId);
            }
            else if (wasMissing || !IsPendingRequestOfReceiver(friendshipLookup.Record,
                answerContext.ReceiverSession.UserId))
            {
                answerContext.Answer.ErrorKey = ErrorKeys.Friends.RequestNotValid;
                _log.WarnFormat("Se rechazó responder una solicitud no válida del jugador {0}.",
                    answerContext.ReceiverSession.UserId);
            }
            else
            {
                ApplyAnswer(answerContext, friendshipLookup.Record);
            }
        }

        private static bool IsPendingRequestOfReceiver(FriendshipRecord friendshipRecord, int receiverUserId)
        {
            bool isPendingRequestOfReceiver = friendshipRecord.State == FriendshipState.Pending
                && friendshipRecord.ReceiverUserId == receiverUserId;

            return isPendingRequestOfReceiver;
        }

        private void ApplyGuestAnswer(FriendRequestAnswerContext answerContext, int friendRequestId)
        {
            bool isAccepted = answerContext.NewState == FriendshipState.Accepted;
            GuestFriendshipChange guestFriendshipChange = _sessionAccess.AnswerGuestFriendRequest(
                friendRequestId, answerContext.ReceiverSession.UserId, isAccepted);

            if (guestFriendshipChange == null)
            {
                answerContext.Answer.ErrorKey = ErrorKeys.Common.Unexpected;
                _log.Error("No se obtuvo el resultado de responder la solicitud de amistad temporal.");
            }
            else if (IsAcceptedWithoutFriendship(guestFriendshipChange, isAccepted))
            {
                answerContext.Answer.ErrorKey = ErrorKeys.Common.Unexpected;
                _log.Error("La aceptación de amistad temporal no contiene la amistad.");
            }
            else if (guestFriendshipChange.Status != GuestFriendshipChangeStatus.Applied)
            {
                answerContext.Answer.ErrorKey = ErrorKeys.Friends.RequestNotValid;
                _log.WarnFormat("Se rechazó responder una solicitud no válida del jugador {0}.",
                    answerContext.ReceiverSession.UserId);
            }
            else if (isAccepted)
            {
                GuestFriendship friendship = guestFriendshipChange.Friendship;
                Friend newFriend = new Friend
                {
                    UserId = friendship.SenderUserId,
                    Nickname = friendship.SenderNickname,
                    AvatarKey = friendship.SenderAvatarKey
                };
                CompleteAcceptance(answerContext, newFriend);
                _log.InfoFormat("El invitado {0} aceptó la solicitud de amistad del jugador {1}.",
                    answerContext.ReceiverSession.UserId, friendship.SenderUserId);
            }
            else
            {
                answerContext.Answer.IsSuccess = true;
                answerContext.Answer.ErrorKey = string.Empty;
                _log.InfoFormat("El invitado {0} rechazó una solicitud de amistad.",
                    answerContext.ReceiverSession.UserId);
            }
        }

        private static bool IsAcceptedWithoutFriendship(GuestFriendshipChange guestFriendshipChange, bool isAccepted)
        {
            bool isAcceptedWithoutFriendship = guestFriendshipChange.Status == GuestFriendshipChangeStatus.Applied
                && isAccepted;

            if (isAcceptedWithoutFriendship)
            {
                isAcceptedWithoutFriendship = guestFriendshipChange.Friendship == null;
            }

            return isAcceptedWithoutFriendship;
        }

        private void ApplyAnswer(FriendRequestAnswerContext answerContext, FriendshipRecord friendshipRecord)
        {
            FriendshipWriteStatus friendshipWriteStatus = _friendshipRepository.AnswerFriendRequest(
                friendshipRecord.FriendshipId, answerContext.ReceiverSession.UserId, answerContext.NewState);

            if (friendshipWriteStatus != FriendshipWriteStatus.Applied)
            {
                answerContext.Answer.ErrorKey = FriendshipErrors.ResolveWriteErrorKey(friendshipWriteStatus);
                _log.WarnFormat("Se rechazó responder una solicitud del jugador {0}: {1}.",
                    answerContext.ReceiverSession.UserId, friendshipWriteStatus);
            }
            else if (answerContext.NewState == FriendshipState.Accepted)
            {
                Friend newFriend = new Friend
                {
                    UserId = friendshipRecord.SenderUserId,
                    Nickname = friendshipRecord.SenderNickname,
                    AvatarKey = friendshipRecord.SenderAvatarKey
                };
                CompleteAcceptance(answerContext, newFriend);
                _log.InfoFormat("El jugador {0} aceptó la solicitud de amistad del jugador {1}.",
                    answerContext.ReceiverSession.UserId, friendshipRecord.SenderUserId);
            }
            else
            {
                answerContext.Answer.IsSuccess = true;
                answerContext.Answer.ErrorKey = string.Empty;
                _log.InfoFormat("El jugador {0} rechazó la solicitud de amistad del jugador {1}.",
                    answerContext.ReceiverSession.UserId, friendshipRecord.SenderUserId);
            }
        }

        private void CompleteAcceptance(FriendRequestAnswerContext answerContext, Friend newFriend)
        {
            answerContext.Answer.Notifications = _friendshipNotifications.CompleteFriendship(
                answerContext.ReceiverSession, newFriend);
            answerContext.Answer.NewFriend = newFriend;
            answerContext.Answer.IsSuccess = true;
            answerContext.Answer.ErrorKey = string.Empty;
        }

        private sealed class FriendRequestAnswerContext
        {
            internal PlayerSession ReceiverSession { get; set; }

            internal FriendshipState NewState { get; set; }

            internal FriendRequestAnswer Answer { get; set; }
        }

        private sealed class FriendRequestAnswer
        {
            internal bool IsSuccess { get; set; }

            internal string ErrorKey { get; set; }

            internal Friend NewFriend { get; set; }

            internal IReadOnlyList<Action> Notifications { get; set; } = Array.Empty<Action>();
        }
    }
}