namespace TLMG.Services.Sessions
{
    public sealed class HeartbeatPulse
    {
        public HeartbeatPulse(HeartbeatChannel channel, int sequence, int confirmedSequence)
        {
            Channel = channel;
            Sequence = sequence;
            ConfirmedSequence = confirmedSequence;
        }

        public HeartbeatChannel Channel { get; }

        public int Sequence { get; }

        public int ConfirmedSequence { get; }
    }
}