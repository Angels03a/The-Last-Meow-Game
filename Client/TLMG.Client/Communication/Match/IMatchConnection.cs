using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    /// <summary>
    /// Provides access to the match authorized by the current room. Events run on the UI thread.
    /// The server decides all game actions and reports errors through resource keys.
    /// </summary>
    public interface IMatchConnection
    {
        event EventHandler RecoveryStateChanged;
        bool IsMatchRecoveryPending { get; }
        bool IsMatchRecoveryExhausted { get; }
        /// <summary>Restarts the recovery of the match after its automatic attempts were exhausted.</summary>
        void RetryMatchRecovery();

        /// <summary>Raised for each new private view. Views with the same or an older version are ignored.</summary>
        event EventHandler<ServerEventArgs<MatchView>> MatchViewChanged;

        /// <summary>Raised with the ErrorKey when the server rejects a subscription or card placement.</summary>
        event EventHandler<ServerEventArgs<string>> MatchErrorReceived;

        /// <summary>Player's catch attempt result.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenCatchResultReceived;

        /// <summary>Player's deadline check result.</summary>
        event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenDeadlineResultReceived;

        /// <summary>Raised when match availability changes.</summary>
        event EventHandler MatchAvailabilityChanged;

        /// <summary>Whether the server accepted the subscription and a valid match view was received.</summary>
        bool IsMatchSubscribed { get; }

        bool CanSendGameplayAction { get; }

        /// <summary>Latest accepted view, or null before the first view arrives.</summary>
        MatchView CurrentMatchView { get; }

        /// <summary>Time since the current view arrived.</summary>
        TimeSpan CurrentMatchViewAge { get; }

        /// <summary>Requests a subscription to the room's match. Events deliver the result and view.</summary>
        /// <returns>
        /// True if already subscribed, pending confirmation, or sent. False if authorization or the send fails.
        /// </returns>
        bool SubscribeToCurrentMatch();

        /// <summary>Sends an attempt to catch the kitten.</summary>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool TryCatchFugitiveKitten();

        /// <summary>Asks the server to check the kitten deadline.</summary>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool CheckFugitiveKittenDeadline();

        /// <summary>Requests to place a card from the hand. The server decides and responds through an event.</summary>
        /// <param name="cardKind">Type of card to place.</param>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool PlaceCard(MatchCardKind cardKind);

        /// <summary>Sends a bid for the server to check.</summary>
        /// <param name="betValue">Number of cards the player promises to reveal.</param>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool PlaceBet(int betValue);

        /// <summary>Requests to fold in the current bidding round.</summary>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool WithdrawFromBet();

        /// <summary>Requests to reveal the top card of a pile.</summary>
        /// <param name="pileOwnerUserId">Identifier of the player whose pile is revealed.</param>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool RevealCard(int pileOwnerUserId);

        /// <summary>Sends the position chosen for the punishment.</summary>
        /// <param name="cardIndex">Displayed slot or hand position of the card to remove.</param>
        /// <returns>True if sent. False without an active subscription or if the send fails.</returns>
        bool ChoosePunishmentCard(int cardIndex);
    }
}