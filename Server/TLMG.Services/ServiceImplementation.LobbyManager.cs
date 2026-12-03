using System;
using System.ServiceModel;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    public partial class ServiceImplementation : ILobbyManager
    {
        private bool _isLobbyChannelObserved;
        private string _lobbyChannelId;

        public void CreateRoom(string sessionToken)
        {
            LogChannelOperation("Lobby", "CreateRoom", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<LobbyRoomTransition> createRoomResult =
                _lobbyService.CreateRoom(CreateLobbyCaller(sessionToken), callback);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(createRoomResult.Notifications);

            void NotifyCaller()
            {
                callback.CreateRoomResult(createRoomResult.OperationResult);
            }
        }

        public void EnterLobby(string sessionToken, int roomId)
        {
            SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
            LogChannelOperation("Lobby", "EnterLobby", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<LobbyRoomTransition> enterLobbyResult =
                _lobbyService.EnterLobby(CreateLobbyCaller(sessionToken), roomId, callback);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(enterLobbyResult.Notifications);

            void NotifyCaller()
            {
                callback.EnterLobbyResult(enterLobbyResult.OperationResult);
            }
        }

        public void LeaveLobby(string sessionToken)
        {
            LogChannelOperation("Lobby", "LeaveLobby", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<OperationResult> leaveLobbyResult =
                _lobbyService.LeaveLobby(sessionToken);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(leaveLobbyResult.Notifications);

            void NotifyCaller()
            {
                callback.LeaveLobbyResult(leaveLobbyResult.OperationResult);
            }
        }

        public void ChangePlayerReadiness(
            string sessionToken,
            PlayerReadinessChange playerReadinessChange)
        {
            LogChannelOperation("Lobby", "ChangePlayerReadiness", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<LobbyRoomTransition> changePlayerReadinessResult =
                _lobbyService.ChangePlayerReadiness(CreateLobbyCaller(sessionToken), playerReadinessChange);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(changePlayerReadinessResult.Notifications);

            void NotifyCaller()
            {
                callback.ChangePlayerReadinessResult(changePlayerReadinessResult.OperationResult);
            }
        }

        public void RequestMatchStart(string sessionToken, MatchStartConfirmation matchStartConfirmation)
        {
            LogChannelOperation("Lobby", "RequestMatchStart", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<MatchStartAuthorization> matchStartAuthorizationDelivery =
                _lobbyService.RequestMatchStart(CreateLobbyCaller(sessionToken), matchStartConfirmation);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(matchStartAuthorizationDelivery.Notifications);

            void NotifyCaller()
            {
                callback.RequestMatchStartResult(matchStartAuthorizationDelivery.OperationResult);
            }
        }

        public void ChangeCardsPerPlayer(
            string sessionToken,
            CardsPerPlayerChange cardsPerPlayerChange)
        {
            LogChannelOperation("Lobby", "ChangeCardsPerPlayer", sessionToken);
            ILobbyManagerCallback callback = GetLobbyCallback();

            ResultWithNotification<LobbyRoomTransition> changeCardsPerPlayerResult =
                _lobbyService.ChangeCardsPerPlayer(CreateLobbyCaller(sessionToken), cardsPerPlayerChange);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(changeCardsPerPlayerResult.Notifications);

            void NotifyCaller()
            {
                callback.ChangeCardsPerPlayerResult(changeCardsPerPlayerResult.OperationResult);
            }
        }

        private ILobbyManagerCallback GetLobbyCallback()
        {
            ILobbyManagerCallback callback = OperationContext.Current.GetCallbackChannel<ILobbyManagerCallback>();
            ObserveLobbyChannel();

            return callback;
        }

        private SessionChannelCaller CreateLobbyCaller(string sessionToken)
        {
            SessionChannelCaller lobbyCaller = new SessionChannelCaller(sessionToken, _lobbyChannelId);

            return lobbyCaller;
        }

        private void ObserveLobbyChannel()
        {
            if (!_isLobbyChannelObserved)
            {
                IContextChannel lobbyChannel = OperationContext.Current.Channel;
                _lobbyChannelId = lobbyChannel.SessionId;
                lobbyChannel.Closed += OnLobbyChannelClosed;
                lobbyChannel.Faulted += OnLobbyChannelFaulted;
                _isLobbyChannelObserved = true;
            }
        }

        private void OnLobbyChannelClosed(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Lobby", "Closed", sender);
            OnLobbyChannelEnded(sender, eventArguments);
        }

        private void OnLobbyChannelFaulted(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Lobby", "Faulted", sender);
            OnLobbyChannelEnded(sender, eventArguments);
        }

        private void OnLobbyChannelEnded(object sender, EventArgs eventArguments)
        {
            RemovePlayerOfLobbyChannel();
        }

        private void RemovePlayerOfLobbyChannel()
        {
            SafeNotifyAll(_lobbyService.LeaveLobbyByChannel(_lobbyChannelId));
        }

        void ILobbyManager.LobbyHeartbeat(string sessionToken, int sequence, int confirmedSequence)
        {
            ILobbyManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<ILobbyManagerCallback>();
            SessionChannelCaller caller = new SessionChannelCaller(sessionToken, _lobbyChannelId);
            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Lobby, sequence, confirmedSequence);
            SafeNotifyAll(_sessionRegistry.ProcessHeartbeat(caller, pulse, callback.LobbyHeartbeatEcho));
        }
    }
}