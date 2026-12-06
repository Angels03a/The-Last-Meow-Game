namespace TLMG.Domain.Repositories
{
    /// <summary>Outcome of creating a player account.</summary>
    public enum PlayerCreationStatus
    {
        /// <summary>The write failed or its outcome could not be confirmed.</summary>
        DataFailure,

        /// <summary>The account and its initial statistics were committed.</summary>
        Created,

        /// <summary>A unique constraint rejected the account and nothing was committed.</summary>
        DuplicateAccount
    }
}