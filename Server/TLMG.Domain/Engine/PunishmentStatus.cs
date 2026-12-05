namespace TLMG.Domain.Engine
{
    public enum PunishmentStatus
    {
        CardRemoved,
        Suspended,
        Resumed,
        PlayerNotInMatch,
        NoPunishmentPending,
        NotTheChooser,
        CardIndexNotValid,
        DeadlineExpired,
        DeadlineNotReached,
        PunishmentSuspended,
        PunishmentNotSuspended,
        NotThePunished,
        RandomIndexNotValid,
        TimeNotUtc,
        MissingRandomSelector,
        DeadlineOutOfRange
    }
}