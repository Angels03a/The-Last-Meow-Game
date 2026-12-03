using System;
using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Domain.Constants;

namespace TLMG.Services.Sessions
{
    public sealed class SessionEnd
    {
        public SessionEnd(PlayerSession playerSession, LobbyMembershipChange roomDeparture,
            IFriendsManagerCallback friendsCallback, IReadOnlyList<IFriendsManagerCallback> presenceRecipientCallbacks)
        {
            UserId = playerSession.UserId;
            Nickname = playerSession.Nickname;
            AvatarKey = AvatarCatalog.NormalizeKey(playerSession.AvatarKey);
            RoomDeparture = roomDeparture;
            FriendsCallback = friendsCallback;
            PresenceRecipientCallbacks = presenceRecipientCallbacks;
        }

        public int UserId { get; }

        public string Nickname { get; }

        public string AvatarKey { get; }

        internal IReadOnlyList<MatchViewDelivery> MatchViews { get; set; } = Array.Empty<MatchViewDelivery>();

        public LobbyMembershipChange RoomDeparture { get; }

        public IFriendsManagerCallback FriendsCallback { get; }

        public IReadOnlyList<IFriendsManagerCallback> PresenceRecipientCallbacks { get; }
    }
}