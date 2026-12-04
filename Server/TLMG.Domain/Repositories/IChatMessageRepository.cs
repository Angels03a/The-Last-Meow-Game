namespace TLMG.Domain.Repositories
{
    /// <summary>Stores chat history as evidence for player reports.</summary>
    public interface IChatMessageRepository
    {
        /// <summary>Stores a chat message already accepted by the server.</summary>
        /// <param name="chatMessageRecord">The accepted message record, which must be non-null.</param>
        /// <returns>
        /// Saved on success, an expected rejection, or DataFailure on a database failure. Persistence failure must not
        /// prevent player delivery.
        /// </returns>
        ChatMessageSaveStatus SaveChatMessage(ChatMessageRecord chatMessageRecord);
    }
}