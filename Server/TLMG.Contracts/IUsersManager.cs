using System.ServiceModel;
using TLMG.Contracts.DataContracts;

namespace TLMG.Contracts
{
    /// <summary>
    /// Request-reply contract for account operations that need an immediate answer because the player cannot
    /// continue without it.
    /// </summary>
    [ServiceContract]
    public interface IUsersManager
    {
        /// <summary>
        /// Validates registration data, checks availability and sends a 6-digit verification code by email.
        /// </summary>
        /// <param name="playerAccountRegistration">Data captured by the player.</param>
        /// <param name="cultureCode">Active client culture code (for example, "es-MX" or "en-US").</param>
        /// <returns>Success or the error key so the client can translate it.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        OperationResult RequestAccountVerificationCode(
            PlayerAccountRegistration playerAccountRegistration,
            string cultureCode);

        /// <summary>
        /// Verifies the 6-digit code and persists the player account in the database upon confirmation.
        /// </summary>
        /// <param name="playerAccountRegistration">Data captured by the player.</param>
        /// <param name="verificationCode">Six-digit code entered by the player.</param>
        /// <returns>Success or the error key so the client can translate it.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        OperationResult CompletePlayerAccountRegistration(
            PlayerAccountRegistration playerAccountRegistration,
            string verificationCode);

        /// <summary>
        /// Generates and sends a new 6-digit verification code to the specified email address.
        /// </summary>
        /// <param name="email">Destination email address.</param>
        /// <param name="cultureCode">Active client culture code.</param>
        /// <returns>Success or the error key.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        OperationResult ResendAccountVerificationCode(string email, string cultureCode);

        /// <summary>Logs a player in and returns the result directly, including the session token.</summary>
        /// <param name="operationLogInRequest">Credentials captured by the player.</param>
        /// <returns>The session data or the error key.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        SessionAuthentication LogIn(LogInCredentials operationLogInRequest);

        /// <summary>Revokes a session when the player has no active match participation.</summary>
        /// <param name="sessionToken">Current token of the session to revoke.</param>
        /// <returns>Whether the session was revoked, or the error key.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        SessionTermination LogOut(string sessionToken);

        /// <summary>Checks whether the session token is still valid.</summary>
        /// <param name="sessionToken">Token of the session to check.</param>
        /// <returns>Success when the session is valid, otherwise the error key.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        OperationResult CheckSession(string sessionToken);

        /// <summary>Retrieves recoverable session references for the authenticated account.</summary>
        /// <param name="sessionToken">Current token of the registered player.</param>
        /// <returns>References of the room and match to recover, or the error key.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        SessionRecovery GetRecoveryContext(string sessionToken);

        /// <summary>
        /// Returns the profile of the session owner so the screen shows server data, not client state.
        /// </summary>
        /// <param name="sessionToken">Token issued at log in that identifies the player.</param>
        /// <returns>The profile data or the error key so the client can translate it.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        PlayerProfile GetPlayerProfile(string sessionToken);

        /// <summary>Updates nickname and avatar of the session owner in a single request-reply operation.</summary>
        /// <param name="updateProfileRequest">Session token and the new profile values.</param>
        /// <returns>Success or the error key so the client can translate it.</returns>
        [OperationContract]
        [FaultContract(typeof(SystemFault))]
        OperationResult UpdatePlayerProfile(PlayerProfileChanges updateProfileRequest);
    }
}