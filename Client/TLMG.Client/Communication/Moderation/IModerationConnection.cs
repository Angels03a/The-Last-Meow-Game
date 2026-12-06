using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    /// <summary>Exposes moderation operations and their individual server confirmations.</summary>
    public interface IModerationConnection
    {
        /// <summary>Raised when the server confirms a block operation.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> BlockPlayerResultReceived;

        /// <summary>Raised when the server confirms an unblock operation.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> UnblockPlayerResultReceived;

        /// <summary>Raised when the server answers the blocked-player lookup.</summary>
        event EventHandler<ServerEventArgs<BlockedPlayerList>> BlockedPlayersReceived;

        /// <summary>Raised when the server answers a report submission.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> ReportPlayerResultReceived;

        /// <summary>Raised when the server answers a vote, without implying expulsion.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> KickVoteResultReceived;

        /// <summary>Raised when unanimous voting removes the local player from a room.</summary>
        event EventHandler<ServerEventArgs<int>> PlayerExpelled;

        /// <summary>Requests a block against another registered player.</summary>
        /// <param name="targetUserId">Identifier of the account to block.</param>
        /// <returns>True if the request was sent; false if there is no registered session or the send fails.</returns>
        bool BlockPlayer(int targetUserId);
        /// <summary>Requests removal of the player's block against another account.</summary>
        /// <param name="targetUserId">Identifier of the blocked account.</param>
        /// <returns>True if the request was sent; false if there is no registered session or the send fails.</returns>
        bool UnblockPlayer(int targetUserId);
        /// <summary>Requests the player's outgoing block list.</summary>
        /// <returns>True if the request was sent; false if there is no registered session or the send fails.</returns>
        bool GetBlockedPlayers();
        /// <summary>Sends a report against another player of the shared room.</summary>
        /// <param name="submission">Target, reason and optional comment of the report.</param>
        /// <returns>True if the request was sent; false if there is no registered session or the send fails.</returns>
        bool ReportPlayer(ReportSubmission submission);
        /// <summary>Sends a vote to expel another participant of the room.</summary>
        /// <param name="vote">Room and participant the vote is against.</param>
        /// <returns>True if the request was sent; false if there is no registered session or the send fails.</returns>
        bool VoteToKick(KickVote vote);
    }
}