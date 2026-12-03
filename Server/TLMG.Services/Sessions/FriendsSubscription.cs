using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Domain.Constants;

namespace TLMG.Services.Sessions
{
    public sealed class FriendsSubscription
    {
        private static readonly IReadOnlyList<int> _noUserIds = new List<int>().AsReadOnly();
        private static readonly IReadOnlyList<IFriendsManagerCallback> _noCallbacks =
            new List<IFriendsManagerCallback>().AsReadOnly();

        private FriendsSubscription(FriendsChangeStatus status, PlayerSession playerSession,
            IReadOnlyList<int> onlineFriendUserIds, IReadOnlyList<IFriendsManagerCallback> presenceRecipientCallbacks)
        {
            Status = status;
            UserId = LobbyMembershipChange.NoUserId;

            if (playerSession != null)
            {
                UserId = playerSession.UserId;
                Nickname = playerSession.Nickname;
                AvatarKey = AvatarCatalog.NormalizeKey(playerSession.AvatarKey);
            }

            OnlineFriendUserIds = onlineFriendUserIds;
            PresenceRecipientCallbacks = presenceRecipientCallbacks;
        }

        public FriendsChangeStatus Status { get; }

        public int UserId { get; }

        public string Nickname { get; }

        public string AvatarKey { get; }

        public IReadOnlyList<int> OnlineFriendUserIds { get; }

        public IReadOnlyList<IFriendsManagerCallback> PresenceRecipientCallbacks { get; }

        public static FriendsSubscription CreateRejected(FriendsChangeStatus status)
        {
            FriendsSubscription friendsSubscription = new FriendsSubscription(
                status, null, _noUserIds, _noCallbacks);

            return friendsSubscription;
        }

        public static FriendsSubscription CreateApplied(PlayerSession playerSession,
            IReadOnlyList<int> onlineFriendUserIds, IReadOnlyList<IFriendsManagerCallback> presenceRecipientCallbacks)
        {
            FriendsSubscription friendsSubscription = new FriendsSubscription(
                FriendsChangeStatus.Applied, playerSession, onlineFriendUserIds, presenceRecipientCallbacks);

            return friendsSubscription;
        }
    }
}