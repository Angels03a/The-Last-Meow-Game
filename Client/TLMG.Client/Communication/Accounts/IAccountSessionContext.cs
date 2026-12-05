using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal interface IAccountSessionContext
    {
        event EventHandler RecoveryStateChanged;

        string SessionToken { get; }

        string PlayerNickname { get; }

        int PlayerUserId { get; }

        bool IsGuestSession { get; }

        bool IsMatchRecoveryPending { get; }

        bool IsMatchRecoveryExhausted { get; }

        bool IsServerRecoveryActive { get; }

        bool StartRegisteredSession(SessionAuthentication logInResult);

        void Disconnect();

        void RetryMatchRecovery();

        SessionRecovery GetRecoveryContext();
    }
}