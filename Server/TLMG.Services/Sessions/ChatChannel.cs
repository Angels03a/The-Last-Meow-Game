using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    public sealed class ChatChannel
    {
        public ChatChannel(
            string sessionToken,
            string channelId,
            IChatManagerCallback callback)
        {
            SessionToken = sessionToken;
            ChannelId = channelId;
            Callback = callback;
        }

        public string SessionToken { get; }

        public string ChannelId { get; }

        public IChatManagerCallback Callback { get; }
    }
}
