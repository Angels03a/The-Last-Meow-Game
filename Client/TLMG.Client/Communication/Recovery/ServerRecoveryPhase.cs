namespace TLMG.Client.Communication
{
    internal enum ServerRecoveryPhase
    {
        Idle,
        Verifying,
        Recovering,
        AwaitingDecision,
        Restoring,
        Recovered,
        Cancelled,
        Exhausted,
        SessionRejected
    }
}
