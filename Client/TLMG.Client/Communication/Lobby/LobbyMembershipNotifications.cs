using System;
using System.Diagnostics;

using log4net;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyMembershipNotifications
    {
        private const int LastPendingLeaveRequest = 1;
        private const string RoomOperationErrorKey = "Common_UnexpectedError";
        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyMembershipNotifications));
        private readonly ServerConnectionManager _connection;
        private readonly LobbyRoomState _roomState;
        private readonly Stopwatch _clock;

        internal LobbyMembershipNotifications(ServerConnectionManager connection, LobbyRoomState roomState,
            Stopwatch clock)
        {
            _connection = connection;
            _roomState = roomState;
            _clock = clock;
        }

        internal event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> CreateRoomResultReceived;
        internal event EventHandler<ServerEventArgs<OperationLobbyRoomResult>> EnterLobbyResultReceived;
        internal event EventHandler<ServerEventArgs<OperationResult>> FinishedMatchLeaveResultReceived;

        internal void NotifyCreateRoomResultReceived(OperationLobbyRoomResult operationCreateRoomResult)
        {
            operationCreateRoomResult = ServerConnectionManager.NormalizeOperationResult(operationCreateRoomResult);
            if (_roomState.IsRoomCreationPending && operationCreateRoomResult.IsSuccess)
            {
                _roomState.BoundRoomId = operationCreateRoomResult.Room?.RoomId;
                _roomState.Apply(operationCreateRoomResult.Room);
            }

            _roomState.IsRoomCreationPending = false;

            CreateRoomResultReceived?.Invoke(
                _connection,
                new ServerEventArgs<OperationLobbyRoomResult>(operationCreateRoomResult));
        }

        internal void NotifyEnterLobbyResultReceived(OperationLobbyRoomResult operationEnterLobbyResult)
        {
            operationEnterLobbyResult = ServerConnectionManager.NormalizeOperationResult(operationEnterLobbyResult);
            if (_connection.IsLobbyRecoveryPending)
            {
                _connection.CompleteRecoveryLobby(operationEnterLobbyResult);
            }
            else if (_roomState.EnteringRoomId.HasValue && _roomState.RoomEntryUntil.HasValue)
            {
                if (_clock.ElapsedMilliseconds >= _roomState.RoomEntryUntil.Value)
                {
                    _connection.CloseLobbyChannel();
                }
                else
                {
                    LobbyRoom enteredRoom = operationEnterLobbyResult.Room;
                    bool isExpectedEntry = operationEnterLobbyResult.IsSuccess
                        && _roomState.IsEnteringRoom(enteredRoom);
                    _roomState.EnteringRoomId = null;
                    _roomState.RoomEntryUntil = null;

                    if (isExpectedEntry)
                    {
                        _roomState.BoundRoomId = enteredRoom.RoomId;
                        _roomState.Apply(enteredRoom);
                    }
                    else if (operationEnterLobbyResult.IsSuccess)
                    {
                        operationEnterLobbyResult =
                            OperationResultNormalizer.CreateFailure<OperationLobbyRoomResult>(RoomOperationErrorKey);
                        _connection.CloseLobbyChannel();
                    }

                    EnterLobbyResultReceived?.Invoke(_connection,
                        new ServerEventArgs<OperationLobbyRoomResult>(operationEnterLobbyResult));
                }
            }
            else
            {
                _log.Warn("Se ignoró una confirmación de entrada a sala sin una entrada pendiente.");
            }
        }

        internal void NotifyLeaveLobbyResultReceived(OperationResult operationLeaveLobbyResult)
        {
            operationLeaveLobbyResult = ServerConnectionManager.NormalizeOperationResult(operationLeaveLobbyResult);
            bool isFinishedLeave = _roomState.FinishedLeaveRoomId.HasValue
                && _roomState.PendingLeaveRequests == LastPendingLeaveRequest;
            if (_roomState.PendingLeaveRequests > LobbyRoomState.NoPendingLeaveRequests)
            {
                _roomState.PendingLeaveRequests--;
            }

            if (isFinishedLeave)
            {
                bool isSameRoom = _roomState.CurrentRoom != null
                    && _roomState.CurrentRoom.RoomId == _roomState.FinishedLeaveRoomId.Value
                    && _roomState.CurrentRoom.MatchId == _roomState.FinishedLeaveMatchId;
                _roomState.FinishedLeaveRoomId = null;
                _roomState.FinishedLeaveMatchId = null;
                if (operationLeaveLobbyResult.IsSuccess && isSameRoom)
                {
                    _connection.ClearCurrentRoom();
                }
                else if (!isSameRoom)
                {
                    operationLeaveLobbyResult =
                        OperationResultNormalizer.CreateFailure<OperationResult>(RoomOperationErrorKey);
                }

                FinishedMatchLeaveResultReceived?.Invoke(
                    _connection, new ServerEventArgs<OperationResult>(operationLeaveLobbyResult));
            }
            else if (!operationLeaveLobbyResult.IsSuccess)
            {
                _log.WarnFormat(
                    "El servidor rechazó la salida de la sala. ErrorKey: {0}.",
                    operationLeaveLobbyResult.ErrorKey);
            }
        }

        internal void NotifyEntryFailure()
        {
            OperationLobbyRoomResult result = OperationResultNormalizer.CreateFailure<OperationLobbyRoomResult>(
                RoomOperationErrorKey);
            EnterLobbyResultReceived?.Invoke(_connection, new ServerEventArgs<OperationLobbyRoomResult>(result));
        }
    }
}