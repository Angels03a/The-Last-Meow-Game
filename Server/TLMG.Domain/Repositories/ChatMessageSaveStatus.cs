namespace TLMG.Domain.Repositories
{
    public enum ChatMessageSaveStatus
    {
        Saved,

        InvalidText,

        UserNotFound,

        InvalidContext,

        DataFailure
    }
}