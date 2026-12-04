using System;

using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    internal sealed class MatchChannel
    {
        internal MatchChannel(string sessionToken, string channelId, Guid matchId, IMatchManagerCallback callback)
        {
            SessionToken = sessionToken;
            ChannelId = channelId;
            MatchId = matchId;
            Callback = callback;
        }

        internal string SessionToken { get; }

        internal string ChannelId { get; }

        internal Guid MatchId { get; }

        internal IMatchManagerCallback Callback { get; }
    }
}
