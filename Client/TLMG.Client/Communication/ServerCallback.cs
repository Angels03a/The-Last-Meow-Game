using System.ServiceModel;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    [CallbackBehavior(UseSynchronizationContext = false)]
    public sealed class ServerCallback : ILobbyManagerCallback, IChatManagerCallback,
        IMatchManagerCallback, ILeaderboardManagerCallback, IHeartbeatCallback
    {
        private readonly ServerConnectionManager _serverConnection;

        HeartbeatState IHeartbeatCallback.Heartbeat { get; } = new HeartbeatState();

        public void LobbyHeartbeatEcho(int sequence, string errorKey)
        {
            HeartbeatEcho(sequence, errorKey);
        }

        public void ChatHeartbeatEcho(int sequence, string errorKey)
        {
            HeartbeatEcho(sequence, errorKey);
        }

        public void MatchHeartbeatEcho(int sequence, string errorKey)
        {
            HeartbeatEcho(sequence, errorKey);
        }

        private void HeartbeatEcho(int sequence, string errorKey)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyHeartbeatEcho(this, sequence, errorKey);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        internal ServerCallback(ServerConnectionManager serverConnection)
        {
            _serverConnection = serverConnection;
        }

        public void GetLeaderboardResult(OperationGetLeaderboardResult operationGetLeaderboardResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyLeaderboardResultReceived(this, operationGetLeaderboardResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToChatResult(OperationResult chatResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyChatSubscriptionResult(this, chatResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void SendChatMessageResult(OperationSendChatMessageResult chatResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyChatSendResult(this, chatResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void OnChatMessageReceived(ChatMessage chatResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyChatMessageReceived(this, chatResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void SubscribeToMatchResult(OperationResult operationSubscribeToMatchResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchSubscriptionResult(this, operationSubscribeToMatchResult);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void TryCatchFugitiveKittenResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyFugitiveKittenResult(this, result, true);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void CheckFugitiveKittenDeadlineResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyFugitiveKittenResult(this, result, false);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void PlaceCardResult(OperationResult operationPlaceCardResult)
        {
            DispatchMatchActionResult(operationPlaceCardResult);
        }

        public void PlaceBetResult(OperationResult operationPlaceBetResult)
        {
            DispatchMatchActionResult(operationPlaceBetResult);
        }

        public void WithdrawFromBetResult(OperationResult operationWithdrawFromBetResult)
        {
            DispatchMatchActionResult(operationWithdrawFromBetResult);
        }

        public void RevealCardResult(OperationResult operationRevealCardResult)
        {
            DispatchMatchActionResult(operationRevealCardResult);
        }

        public void ChoosePunishmentCardResult(OperationResult operationChoosePunishmentCardResult)
        {
            DispatchMatchActionResult(operationChoosePunishmentCardResult);
        }

        private void DispatchMatchActionResult(OperationResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchActionResult(this, result);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void OnMatchViewChanged(MatchView matchView)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchViewReceived(this, matchView);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void ChangeCardsPerPlayerResult(OperationLobbyRoomResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyChangeCardsPerPlayerResultReceived(result);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void CreateRoomResult(OperationLobbyRoomResult operationCreateRoomResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyCreateRoomResultReceived(operationCreateRoomResult);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void EnterLobbyResult(OperationLobbyRoomResult operationEnterLobbyResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyEnterLobbyResultReceived(operationEnterLobbyResult);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void LeaveLobbyResult(OperationResult operationLeaveLobbyResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyLeaveLobbyResultReceived(operationLeaveLobbyResult);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void OnPlayerExpelled(int roomId)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyPlayerExpelled(this, roomId);
            }

            _serverConnection.RunOnInterface(DeliverNotification);
        }

        public void OnLobbyRoomChanged(LobbyRoom lobbyRoom)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyLobbyRoomChanged(lobbyRoom);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void ChangePlayerReadinessResult(OperationLobbyRoomResult changePlayerReadinessResult)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyReadinessResultReceived(changePlayerReadinessResult);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }

        public void RequestMatchStartResult(OperationRequestMatchStartResult result)
        {
            void DeliverNotification()
            {
                _serverConnection.NotifyMatchStartResultReceived(result);
            }

            _serverConnection.RunOnInterfaceIfCurrent(this, DeliverNotification);
        }
    }
}