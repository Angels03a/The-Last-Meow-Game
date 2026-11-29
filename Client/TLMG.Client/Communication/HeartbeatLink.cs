using System;
using System.ServiceModel;

namespace TLMG.Client.Communication
{
    internal readonly struct HeartbeatLink
    {
        internal HeartbeatLink(IHeartbeatCallback callback, IClientChannel channel, int offsetMilliseconds,
            Action<string, int, int> send, Action close)
        {
            Callback = callback;
            Channel = channel;
            OffsetMilliseconds = offsetMilliseconds;
            Send = send;
            Close = close;
        }

        internal IHeartbeatCallback Callback { get; }
        internal IClientChannel Channel { get; }
        internal int OffsetMilliseconds { get; }
        internal Action<string, int, int> Send { get; }
        internal Action Close { get; }
    }
}