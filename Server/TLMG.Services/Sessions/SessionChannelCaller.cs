namespace TLMG.Services.Sessions
{
    public sealed class SessionChannelCaller
    {
        public SessionChannelCaller(string sessionToken, string channelId)
        {
            SessionToken = sessionToken;
            ChannelId = channelId;
        }

        public string SessionToken { get; }

        public string ChannelId { get; }

        public bool HasSessionAndChannel => !string.IsNullOrEmpty(SessionToken) && !string.IsNullOrEmpty(ChannelId);
    }
}