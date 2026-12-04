using System;

namespace TLMG.Client.Communication
{
    public sealed class ServerEventArgs<TPayload> : EventArgs
    {
        public ServerEventArgs(TPayload payload)
        {
            Payload = payload;
        }

        public TPayload Payload { get; }
    }
}