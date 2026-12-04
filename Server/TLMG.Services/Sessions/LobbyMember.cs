using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    internal sealed class LobbyMember
    {
        public LobbyMember(int userId, string channelId, ILobbyManagerCallback callback)
        {
            UserId = userId;
            ChannelId = channelId;
            Callback = callback;
        }

        public int UserId { get; }

        public string ChannelId { get; }

        public ILobbyManagerCallback Callback { get; }
    }
}