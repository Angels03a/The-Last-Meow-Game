namespace TLMG.Domain.Engine
{
    public enum ChallengeRevealStatus
    {
        Revealed,

        ChallengeSucceeded,

        ChallengeFailed,

        PlayerNotInMatch,

        NoChallengeInProgress,

        NotTheBettor,

        PileOwnerNotInMatch,

        OwnPileFirst,

        PileFullyRevealed,
        TimeNotUtc
    }
}
