using System.Collections.Generic;

using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    /// <summary>Maintains friends channels and online presence for active sessions.</summary>
    public interface IFriendsChannelRegistry : ISessionLookup
    {
        /// <summary>Registers the friends channel and captures public identity and presence.</summary>
        /// <param name="caller">Session and channel identity supplied by the caller.</param>
        /// <param name="friendsCallback">Callback for the current friends channel.</param>
        /// <param name="friendUserIds">Accepted friend identifiers, including temporary friendships.</param>
        /// <returns>Applied or rejected subscription. Invoke callbacks outside the registry lock.</returns>
        FriendsSubscription SubscribeFriendsChannel(SessionChannelCaller caller,
            IFriendsManagerCallback friendsCallback, IReadOnlyList<int> friendUserIds);

        /// <summary>Updates both online friends channels without invoking callbacks.</summary>
        /// <param name="firstUserId">First participant identifier.</param>
        /// <param name="secondUserId">Second participant identifier.</param>
        /// <returns>Presence and callbacks for both players; offline callbacks are null.</returns>
        FriendsAddition AddFriendshipToOnlineChannels(int firstUserId, int secondUserId);

        /// <summary>Finds a friends channel callback for notification outside the lock.</summary>
        /// <param name="userId">Player identifier.</param>
        /// <returns>The callback, or null if the player has no friends channel.</returns>
        IFriendsManagerCallback FindFriendsCallbackOfUser(int userId);

        /// <summary>Detaches a closed or failed friends channel only if it is still current.</summary>
        /// <param name="channelId">Closed or failed friends channel identifier.</param>
        /// <param name="sessionEnd">Departure details, or null if no channel was detached.</param>
        /// <returns>True if the current friends channel was detached.</returns>
        bool TryEndSessionByFriendsChannel(string channelId, out SessionEnd sessionEnd);
    }
}