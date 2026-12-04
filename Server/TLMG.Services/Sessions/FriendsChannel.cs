using System.Collections.Generic;

using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    internal sealed class FriendsChannel
    {
        public FriendsChannel(
            int userId,
            string channelId,
            IFriendsManagerCallback callback,
            IReadOnlyList<int> friendUserIds)
        {
            UserId = userId;
            ChannelId = channelId;
            Callback = callback;
            FriendUserIds = friendUserIds;
        }

        public int UserId { get; }

        public string ChannelId { get; }

        public IFriendsManagerCallback Callback { get; }

        public IReadOnlyList<int> FriendUserIds { get; }
    }
}