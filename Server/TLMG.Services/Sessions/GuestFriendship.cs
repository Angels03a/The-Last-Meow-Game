using TLMG.Domain.Constants;

namespace TLMG.Services.Sessions
{
    public sealed class GuestFriendship
    {
        public int FriendshipId { get; internal set; }

        public int SenderUserId { get; internal set; }

        public int ReceiverUserId { get; internal set; }

        public string SenderNickname { get; internal set; }

        public string ReceiverNickname { get; internal set; }

        public string SenderAvatarKey { get; internal set; } = AvatarCatalog.DefaultAvatarKey;

        public string ReceiverAvatarKey { get; internal set; } = AvatarCatalog.DefaultAvatarKey;

        public GuestFriendshipState State { get; internal set; }

        internal GuestFriendship CreateSnapshot(PlayerSession senderSession, PlayerSession receiverSession,
            GuestFriendshipState friendshipState)
        {
            GuestFriendship friendshipSnapshot = new GuestFriendship
            {
                FriendshipId = FriendshipId,
                SenderUserId = SenderUserId,
                ReceiverUserId = ReceiverUserId,
                SenderNickname = SenderNickname,
                ReceiverNickname = ReceiverNickname,
                SenderAvatarKey = AvatarCatalog.NormalizeKey(SenderAvatarKey),
                ReceiverAvatarKey = AvatarCatalog.NormalizeKey(ReceiverAvatarKey),
                State = friendshipState
            };

            if (senderSession != null)
            {
                friendshipSnapshot.SenderNickname = senderSession.Nickname;
                friendshipSnapshot.SenderAvatarKey = AvatarCatalog.NormalizeKey(senderSession.AvatarKey);
            }

            if (receiverSession != null)
            {
                friendshipSnapshot.ReceiverNickname = receiverSession.Nickname;
                friendshipSnapshot.ReceiverAvatarKey = AvatarCatalog.NormalizeKey(receiverSession.AvatarKey);
            }

            return friendshipSnapshot;
        }
    }
}