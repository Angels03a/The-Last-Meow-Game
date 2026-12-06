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
        private readonly object _eventSender;
        private readonly MatchRecoveryState _recoveryState;
        private readonly Action<LobbyRoomTransition> _completeRecovery;
        private readonly Action _closeLobby;
        private readonly Action _clearRoom;
        private readonly LobbyRoomState _roomState;
        private readonly Stopwatch _clock;

        internal LobbyMembershipNotifications(object eventSender, LobbyRoomState roomState,
            Stopwatch clock, MatchRecoveryState recoveryState, Action<LobbyRoomTransition> completeRecovery,
            Action closeLobby, Action clearRoom)
        {
            _eventSender = eventSender;
            _recoveryState = recoveryState;
            _completeRecovery = completeRecovery;
            _closeLobby = closeLobby;
            _clearRoom = clearRoom;
            _roomState = roomState;
            _clock = clock;
        }

        internal event EventHandler<ServerEventArgs<LobbyRoomTransition>> CreateRoomResultReceived;
        internal event EventHandler<ServerEventArgs<LobbyRoomTransition>> EnterLobbyResultReceived;
        internal event EventHandler<ServerEventArgs<OperationResult>> FinishedMatchLeaveResultReceived;

        internal void NotifyCreateRoomResultReceived(LobbyRoomTransition operationCreateRoomResult)
        {
            operationCreateRoomResult = OperationResultNormalizer.Normalize(
                operationCreateRoomResult, RoomOperationErrorKey);
            if (_roomState.IsRoomCreationPending && operationCreateRoomResult.IsSuccess)
            {
                _roomState.BoundRoomId = operationCreateRoomResult.Room?.RoomId;
                _roomState.Apply(operationCreateRoomResult.Room);
            }

            _roomState.IsRoomCreationPending = false;

            CreateRoomResultReceived?.Invoke(
                _eventSender,
                new ServerEventArgs<LobbyRoomTransition>(operationCreateRoomResult));
        }

        internal void NotifyEnterLobbyResultReceived(LobbyRoomTransition operationEnterLobbyResult)
        {
            operationEnterLobbyResult = OperationResultNormalizer.Normalize(
                operationEnterLobbyResult, RoomOperationErrorKey);
            if (_recoveryState.LobbyUntil.HasValue)
            {
                _completeRecovery(operationEnterLobbyResult);
            }
            else if (_roomState.EnteringRoomId.HasValue && _roomState.RoomEntryUntil.HasValue)
            {
                if (_clock.ElapsedMilliseconds >= _roomState.RoomEntryUntil.Value)
                {
                    _closeLobby();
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
                            OperationResultNormalizer.CreateFailure<LobbyRoomTransition>(RoomOperationErrorKey);
                        _closeLobby();
                    }

                    EnterLobbyResultReceived?.Invoke(_eventSender,
                        new ServerEventArgs<LobbyRoomTransition>(operationEnterLobbyResult));
                }
            }
            else
            {
                _log.Warn("Se ignoró una confirmación de entrada a sala sin una entrada pendiente.");
            }
        }

        internal void NotifyLeaveLobbyResultReceived(OperationResult operationLeaveLobbyResult)
        {
            operationLeaveLobbyResult = OperationResultNormalizer.Normalize(
                operationLeaveLobbyResult, RoomOperationErrorKey);
            bool isFinishedLeave = _roomState.FinishedLeaveRoomId.HasValue
                && _roomState.PendingLeaveRequests == LastPendingLeaveRequest;
            if (_roomState.PendingLeaveRequests > LobbyRoomState.NoPendingLeaveRequests)
            {
                _roomState.PendingLeaveRequests--;
            }

            if (isFinishedLeave)
            {
                CompleteFinishedMatchLeave(operationLeaveLobbyResult);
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
            LobbyRoomTransition result = OperationResultNormalizer.CreateFailure<LobbyRoomTransition>(
                RoomOperationErrorKey);
            EnterLobbyResultReceived?.Invoke(_eventSender, new ServerEventArgs<LobbyRoomTransition>(result));
        }

        private void CompleteFinishedMatchLeave(OperationResult operationLeaveLobbyResult)
        {
            bool isSameRoom = _roomState.CurrentRoom != null && IsFinishedLeaveTarget();
            _roomState.FinishedLeaveRoomId = null;
            _roomState.FinishedLeaveMatchId = null;
            if (operationLeaveLobbyResult.IsSuccess && isSameRoom)
            {
                _clearRoom();
            }
            else if (!isSameRoom)
            {
                operationLeaveLobbyResult =
                    OperationResultNormalizer.CreateFailure<OperationResult>(RoomOperationErrorKey);
            }

            FinishedMatchLeaveResultReceived?.Invoke(
                _eventSender, new ServerEventArgs<OperationResult>(operationLeaveLobbyResult));
        }

        private bool IsFinishedLeaveTarget()
        {
            return _roomState.CurrentRoom.RoomId == _roomState.FinishedLeaveRoomId.Value
                && _roomState.CurrentRoom.MatchId == _roomState.FinishedLeaveMatchId;
        }
    }
}