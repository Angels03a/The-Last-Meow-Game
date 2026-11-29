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

        bool StartRegisteredSession(OperationLogInResult logInResult);

        void Disconnect();

        void RetryMatchRecovery();

        OperationRecoveryContextResult GetRecoveryContext();
    }
}