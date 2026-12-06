using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    /// <summary>
    /// Exposes player sign-in and registration to view models (D-70). The connection manager owns the session (D-60).
    /// Results carry server error keys for translation by the screen. Network and unexpected failures have their own
    /// error keys.
    /// </summary>
    public interface IAccountsConnection
    {
        event EventHandler RecoveryStateChanged;

        bool IsMatchRecoveryPending { get; }

        bool IsMatchRecoveryExhausted { get; }

        /// <summary>Gets whether a general recovery of the server communication is in progress.</summary>
        bool IsServerRecoveryActive { get; }

        /// <summary>Gets the signed-in player's display nickname, or null when there is no session.</summary>
        string PlayerNickname { get; }

        /// <summary>Gets the user id of the session; negative for a guest and zero when there is no session.</summary>
        int PlayerUserId { get; }

        /// <summary>Gets whether the current session is a guest session, as decided by the server at log in.</summary>
        bool IsGuestSession { get; }

        /// <summary>Restarts the recovery of the match after its automatic attempts were exhausted.</summary>
        void RetryMatchRecovery();

        /// <summary>
        /// Signs in a registered player and retains the session when the server accepts the credentials.
        /// </summary>
        /// <param name="email">Email address entered by the player.</param>
        /// <param name="password">Password entered by the player.</param>
        /// <returns>
        /// The server result or a failure with an error key if the connection or session could not be opened. The
        /// result is always present. Its SessionToken is always null because the connection manager owns the token.
        /// </returns>
        SessionAuthentication LogIn(string email, string password);

        /// <summary>
        /// Starts a temporary guest session; nothing about it is saved, so it is lost when the session ends.
        /// </summary>
        /// <returns>
        /// The server result, or a failed result with its ErrorKey; never null and its SessionToken is always null.
        /// </returns>
        SessionAuthentication StartGuestSession();

        /// <summary>
        /// Releases the channels and clears the player's session state. Safe to call without an active session.
        /// </summary>
        /// <returns>The server result of the revocation, or a failure with its error key; never null.</returns>
        SessionTermination LogOut();

        /// <summary>Looks up the room and match the current session can recover.</summary>
        /// <returns>The room and match references the session can recover, or a failure with its error key.</returns>
        SessionRecovery GetRecoveryContext();

        /// <summary>Requests a verification code for the registration data without creating the account yet.</summary>
        /// <param name="playerAccountRegistration">Registration data entered by the player.</param>
        /// <param name="cultureCode">Culture code of the language of the email.</param>
        /// <returns>Success, or the error key of the rejection or connection failure.</returns>
        OperationResult RequestAccountVerificationCode(
            PlayerAccountRegistration playerAccountRegistration,
            string cultureCode);

        /// <summary>Creates the account when the verification code is valid.</summary>
        /// <param name="playerAccountRegistration">Registration data entered by the player.</param>
        /// <param name="verificationCode">Code received by email.</param>
        /// <returns>Success, or the error key of the rejection or connection failure.</returns>
        OperationResult CompletePlayerAccountRegistration(
            PlayerAccountRegistration playerAccountRegistration,
            string verificationCode);

        /// <summary>Sends a new verification code to the pending registration.</summary>
        /// <param name="email">Email address of the pending registration.</param>
        /// <param name="cultureCode">Culture code of the language of the email.</param>
        /// <returns>Success, or the error key of the rejection or connection failure.</returns>
        OperationResult ResendAccountVerificationCode(string email, string cultureCode);
    }
}