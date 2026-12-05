namespace TLMG.Domain.Engine
{
    public enum FinalStandingsStatus
    {
        NotCalculated = 0,

        Calculated,

        MatchNotFinished,

        MissingMatch,

        MissingGuestPlayerIds,

        GuestNotInMatch,

        MissingModeRules,

        InvalidCountedPlayerCount,

        InvalidPosition,

        MatchCancelled
    }
}
