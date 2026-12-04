namespace TLMG.Domain.Engine
{
    public enum PlayerExitStatus
    {
        RoundRestarted,
        MatchFinished,
        EliminatedPlayerLeft,
        MatchAlreadyFinished,
        PlayerNotInMatch,
        PlayerAlreadyLeft,
        PunishmentCancelled,
        PunishmentResolvedAtRandom,
        ExitRecorded,
        RandomIndexNotValid,
        InvalidExit,
        MissingRandomSelector,
        InvalidSimultaneousExits
    }
}