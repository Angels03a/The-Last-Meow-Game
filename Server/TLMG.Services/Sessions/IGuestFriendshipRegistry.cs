using System.Collections.Generic;

namespace TLMG.Services.Sessions
{
    /// <summary>
    /// Manages session-scoped friendships and requests involving guest players.
    /// </summary>
    public interface IGuestFriendshipRegistry
    {
        /// <summary>Finds an active guest by nickname.</summary>
        /// <param name="nickname">Nickname of the guest.</param>
        /// <param name="guestUserId">Identifier of the guest when found.</param>
        /// <param name="guestNickname">Nickname of the guest when found.</param>
        /// <returns>True when an active guest matches.</returns>
        bool TryFindGuestByNickname(string nickname, out int guestUserId, out string guestNickname);

        /// <summary>Creates a session-scoped friend request towards a guest.</summary>
        /// <param name="senderUserId">Player who sends the request.</param>
        /// <param name="guestUserId">Guest who receives the request.</param>
        /// <returns>Outcome of the request.</returns>
        GuestFriendshipChange CreateGuestFriendRequest(int senderUserId, int guestUserId);

        /// <summary>Accepts or declines a friend request received by a guest.</summary>
        /// <param name="requestId">Identifier of the request.</param>
        /// <param name="receiverUserId">Guest who answers.</param>
        /// <param name="isAccepted">True to accept the request, false to decline it.</param>
        /// <returns>Outcome of the answer.</returns>
        GuestFriendshipChange AnswerGuestFriendRequest(int requestId, int receiverUserId, bool isAccepted);

        /// <summary>Checks whether two players are friends through a guest friendship.</summary>
        /// <param name="userId">First player of the pair.</param>
        /// <param name="otherUserId">Second player of the pair.</param>
        /// <returns>True when the pair has an accepted guest friendship.</returns>
        bool AreGuestFriends(int userId, int otherUserId);

        /// <summary>Retrieves the guest friendships and requests of a player.</summary>
        /// <param name="userId">Player whose guest friendships are retrieved.</param>
        /// <returns>Copy of the guest friendships of the player.</returns>
        IReadOnlyList<GuestFriendship> FindGuestFriendships(int userId);
    }
}