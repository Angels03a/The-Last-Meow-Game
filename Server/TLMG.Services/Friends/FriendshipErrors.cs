using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Sessions;

namespace TLMG.Services.Friends
{
    internal static class FriendshipErrors
    {
        internal static string ResolveWriteErrorKey(FriendshipWriteStatus friendshipWriteStatus)
        {
            string errorKey = ErrorKeys.Common.Unexpected;

            if (friendshipWriteStatus == FriendshipWriteStatus.DuplicatePair)
            {
                errorKey = ErrorKeys.Friends.RequestAlreadySent;
            }
            else if (friendshipWriteStatus == FriendshipWriteStatus.StateChanged)
            {
                errorKey = ErrorKeys.Friends.RequestNotValid;
            }

            return errorKey;
        }

        internal static ResultWithNotification<FriendRequestConfirmation> RejectFriendRequest(string errorKey)
        {
            FriendRequestConfirmation rejectedRequest = new FriendRequestConfirmation { ErrorKey = errorKey };
            ResultWithNotification<FriendRequestConfirmation> requestDelivery =
                new ResultWithNotification<FriendRequestConfirmation>(rejectedRequest);

            return requestDelivery;
        }
    }
}