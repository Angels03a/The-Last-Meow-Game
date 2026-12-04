namespace TLMG.Domain.Engine
{
    public enum CardPlacementStatus
    {
        Placed,

        PlayerNotInMatch,

        BetInProgress,

        NotPlayersTurn,

        HandEmpty,

        CardNotInHand,

        PunishmentPending,

        MatchFinished
    }
}
