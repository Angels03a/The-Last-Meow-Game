namespace TLMG.Client.Communication
{
    internal interface IHeartbeatCallback
    {
        HeartbeatState Heartbeat { get; }
    }
}