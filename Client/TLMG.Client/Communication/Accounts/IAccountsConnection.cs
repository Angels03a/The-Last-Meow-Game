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
        SessionTermination LogOut();

        /// <summary>Looks up the room and match the current session can recover.</summary>
        SessionRecovery GetRecoveryContext();

        OperationResult RequestAccountVerificationCode(
            PlayerAccountRegistration playerAccountRegistration,
            string cultureCode);

        OperationResult CompletePlayerAccountRegistration(
            PlayerAccountRegistration playerAccountRegistration,
            string verificationCode);

        OperationResult ResendAccountVerificationCode(string email, string cultureCode);
    }
}