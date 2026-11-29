using System;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager
    {
        public event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> ReadinessResultReceived;

        public event EventHandler<ServerEventArgs<OperationRequestMatchStartResult>> MatchStartResultReceived;

        public LobbyCountdown Countdown { get; } = new LobbyCountdown();

        public bool ChangePlayerReadiness(bool isReadyToStartMatch)
        {
            bool wasChangePlayerReadinessSent = false;
            bool hasLobbyChannel = CurrentRoom != null && _lobbyChannel.IsAvailable;

            if (hasLobbyChannel)
            {
                OperationChangePlayerReadinessRequest changePlayerReadinessRequest =
                    new OperationChangePlayerReadinessRequest
                    {
                        RoomId = CurrentRoom.RoomId,
                        IsReady = isReadyToStartMatch
                    };

                void SendReadiness()
                {
                    _lobbyChannel.Client.ChangePlayerReadiness(_sessionToken, changePlayerReadinessRequest);
                }

                wasChangePlayerReadinessSent = TrySend(
                    SendReadiness,
                    "cambiar el estado Listo", CloseLobbyChannel);
            }

            return wasChangePlayerReadinessSent;
        }

        internal void NotifyReadinessResultReceived(OperationLobbyRoomResult changePlayerReadinessResult)
        {
            changePlayerReadinessResult = NormalizeOperationResult(changePlayerReadinessResult);
            if (changePlayerReadinessResult != null)
            {
                NotifyLobbyRoomChanged(changePlayerReadinessResult.Room);
                ReadinessResultReceived?.Invoke(
                    this,
                    new ServerEventArgs<OperationLobbyRoomResult>(changePlayerReadinessResult));
            }
        }

        internal void NotifyMatchStartResultReceived(OperationRequestMatchStartResult requestMatchStartResult)
        {
            requestMatchStartResult = NormalizeOperationResult(requestMatchStartResult);
            if (requestMatchStartResult != null)
            {
                NotifyLobbyRoomChanged(requestMatchStartResult.Room);
                Countdown.ApplyMatchStartResult(requestMatchStartResult);
                MatchStartResultReceived?.Invoke(
                    this,
                    new ServerEventArgs<OperationRequestMatchStartResult>(requestMatchStartResult));
            }
        }

        private void OnCountdownStartRequested(object sender, ServerEventArgs<long> eventArguments)
        {
            bool hasLobbyChannel = CurrentRoom != null && _lobbyChannel.IsAvailable;

            if (hasLobbyChannel)
            {
                bool isCurrentCountdown = CurrentRoom.CountdownId == eventArguments.Payload;

                if (isCurrentCountdown && !CurrentRoom.InGame)
                {
                    OperationMatchStartRequest requestMatchStartResult = new OperationMatchStartRequest
                    {
                        RoomId = CurrentRoom.RoomId,
                        CountdownId = eventArguments.Payload
                    };

                    void SendMatchStart()
                    {
                        _lobbyChannel.Client.RequestMatchStart(_sessionToken, requestMatchStartResult);
                    }

                    TrySend(
                        SendMatchStart,
                        "solicitar el inicio autorizado de partida", CloseLobbyChannel);
                }
            }
        }

        private bool IsNewerRoomSnapshot(LobbyRoom lobbyRoom)
        {
            bool isNewer = lobbyRoom != null;

            if (IsSameRoom(CurrentRoom, lobbyRoom))
            {
                isNewer = lobbyRoom.Version > CurrentRoom.Version;
            }

            return isNewer;
        }

        private void ApplyRoomSnapshot(LobbyRoom lobbyRoom, bool publish = true)
        {
            if (IsNewerRoomSnapshot(lobbyRoom))
            {
                if (!IsSameRoom(CurrentRoom, lobbyRoom))
                {
                    _chatConnection.RecoveryAttempts = 0;
                }
                CurrentRoom = lobbyRoom;
                Countdown.ApplyRoom(lobbyRoom);
                if (publish)
                {
                    LobbyRoomChanged?.Invoke(this, new ServerEventArgs<LobbyRoom>(lobbyRoom));
                }
            }
        }
    }
}