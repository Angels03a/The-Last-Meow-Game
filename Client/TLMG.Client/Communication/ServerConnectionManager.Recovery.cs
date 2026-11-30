using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        private const int NoFriendsRecoveryAttempts = 0;
        private readonly MatchRecoveryState _recoveryState;
        private readonly MatchRecovery _matchRecovery;
        private readonly LobbyRecovery _lobbyRecovery;
        private readonly RecoveryCoordinator _recoveryCoordinator;
        private readonly RecoveryContextConnection _recoveryContextConnection;

        public event EventHandler RecoveryStateChanged
        {
            add { _recoveryState.Changed += value; }
            remove { _recoveryState.Changed -= value; }
        }

        internal event EventHandler<ServerEventArgs<MatchView>> MatchRecoveryReady
        {
            add { _recoveryState.Ready += value; }
            remove { _recoveryState.Ready -= value; }
        }

        internal event EventHandler MatchContextEnded
        {
            add { _recoveryState.ContextEnded += value; }
            remove { _recoveryState.ContextEnded -= value; }
        }

        public bool IsMatchRecoveryPending { get { return _recoveryState.IsPending; } }
        public bool IsMatchRecoveryExhausted { get { return _recoveryState.IsExhausted; } }

        public void RetryMatchRecovery()
        {
            _matchRecovery.Retry();
        }

        internal void RequestRecovery()
        {
            _matchRecovery.Request();
        }

        internal void HandleRejectedMatchSubscription(string errorKey)
        {
            _matchRecovery.HandleRejectedSubscription(errorKey);
        }

        internal void RequestFriendsRecovery()
        {
            _recoveryCoordinator.FriendsRecoveryAttempts = NoFriendsRecoveryAttempts;
        }

        internal void ConfirmFriendsSubscription()
        {
            _recoveryCoordinator.FriendsSubscriptionUntil = null;
            _recoveryCoordinator.FriendsRecoveryAttempts = NoFriendsRecoveryAttempts;
        }

        internal void CompleteRecoveryLobby(OperationLobbyRoomResult result)
        {
            _lobbyRecovery.Complete(result);
        }

        public OperationRecoveryContextResult GetRecoveryContext()
        {
            OperationRecoveryContextResult context = _recoveryContextConnection.GetRecoveryContext();

            return context;
        }
    }
}