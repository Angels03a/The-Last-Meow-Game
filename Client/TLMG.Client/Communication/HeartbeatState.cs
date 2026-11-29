namespace TLMG.Client.Communication
{
    internal sealed class HeartbeatState
    {
        internal long? HeartbeatDue { get; set; }
        internal long LastHeartbeatEchoAt { get; set; }
        internal int HeartbeatSequence { get; set; }
        internal int PendingHeartbeat { get; set; }
        internal int ConfirmedHeartbeat { get; set; }
    }
}