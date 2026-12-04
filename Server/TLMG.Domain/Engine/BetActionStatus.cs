namespace TLMG.Domain.Engine
{
    public enum BetActionStatus
    {
        Accepted,

        PlayerNotInMatch,

        NotPlayersTurn,

        BetInProgress,

        NoBetInProgress,

        TableEmpty,

        EmptyHandRequiresBetOfOne,

        BetValueNotValid,

        NoCardPlacedInRound,

        PunishmentPending,

        MatchFinished
    }
}
