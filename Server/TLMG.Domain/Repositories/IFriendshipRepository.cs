namespace TLMG.Domain.Repositories
{
    /// <summary>
    /// Provides account friendship persistence independently of request direction.
    /// </summary>
    public interface IFriendshipRepository
    {
        /// <summary>Retrieves accepted friends without duplicates and reports lookup failure separately.</summary>
        /// <param name="userId">Account whose accepted friends are retrieved.</param>
        /// <returns>A non-null lookup and list. Check the success flag even when the list is empty.</returns>
        FriendListLookup FindAcceptedFriends(int userId);

        /// <summary>
        /// Checks accepted friendship in either direction. DataFailure must not be interpreted
        /// as either an accepted or a missing friendship.
        /// </summary>
        /// <param name="userId">First account of the pair.</param>
        /// <param name="otherUserId">Second account of the pair.</param>
        /// <returns>Accepted, missing or data failure status of the pair.</returns>
        FriendshipLookupStatus FindFriendshipStatus(int userId, int otherUserId);

        /// <summary>Resolves a friendship candidate by a validated and trimmed nickname.</summary>
        /// <param name="nickname">Validated and trimmed nickname of the candidate.</param>
        /// <returns>A non-null lookup with the candidate or the reason it was not found.</returns>
        FriendCandidateLookup FindFriendCandidateByNickname(string nickname);

        /// <summary>Retrieves a friendship record regardless of its request direction.</summary>
        /// <param name="userId">First account of the pair.</param>
        /// <param name="otherUserId">Second account of the pair.</param>
        /// <returns>A non-null lookup with the record, if any, or the data failure.</returns>
        FriendshipRecordLookup FindFriendshipRecord(int userId, int otherUserId);

        /// <summary>Retrieves the friendship record associated with a request identifier.</summary>
        /// <param name="friendshipId">Identifier of the friendship request.</param>
        /// <returns>A non-null lookup with the record, if any, or the data failure.</returns>
        FriendshipRecordLookup FindFriendshipRecordById(int friendshipId);

        /// <summary>Retrieves both incoming and outgoing pending requests.</summary>
        /// <param name="userId">Account whose incoming and outgoing requests are retrieved.</param>
        /// <returns>A non-null lookup and list. Check the success flag even when the list is empty.</returns>
        PendingFriendRequestsLookup FindPendingFriendRequests(int userId);

        /// <summary>
        /// Creates a pending request. Applied includes the new request identifier; DuplicatePair
        /// indicates that the pair already has a record.
        /// </summary>
        /// <param name="senderUserId">Account that sends the request.</param>
        /// <param name="receiverUserId">Account that receives the request.</param>
        /// <returns>Outcome of the write, including the new request identifier when applied.</returns>
        FriendshipWriteResult CreateFriendRequest(int senderUserId, int receiverUserId);

        /// <summary>
        /// Reopens a rejected request with the current sender and receiver without a waiting period.
        /// StateChanged indicates that the record is no longer rejected.
        /// </summary>
        /// <param name="friendshipId">Identifier of the rejected request.</param>
        /// <param name="senderUserId">Account that sends the renewed request.</param>
        /// <param name="receiverUserId">Account that receives the renewed request.</param>
        /// <returns>Outcome of the write.</returns>
        FriendshipWriteStatus ReactivateFriendRequest(int friendshipId, int senderUserId, int receiverUserId);

        /// <summary>
        /// Accepts or rejects a request only while it is pending and belongs to the authenticated receiver.
        /// StateChanged indicates that these conditions no longer hold.
        /// </summary>
        /// <param name="friendshipId">Identifier of the pending request.</param>
        /// <param name="receiverUserId">Account that answers; it must be the receiver of the request.</param>
        /// <param name="newState">Accepted or rejected state to store.</param>
        /// <returns>Outcome of the write.</returns>
        FriendshipWriteStatus AnswerFriendRequest(int friendshipId, int receiverUserId, FriendshipState newState);
    }
}