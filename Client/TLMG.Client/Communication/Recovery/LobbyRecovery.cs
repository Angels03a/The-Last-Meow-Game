using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyRecovery
    {
        private readonly SessionState _session;
        private readonly Stopwatch _clock;
        private readonly MatchRecoveryState _state;
        private readonly LobbyRoomState _roomState;
        private readonly LobbyChannel _channel;
        private readonly Func<bool> _openLobby;
        private readonly Action _closeLobby;
        private readonly Func<Action, string, Action, bool> _trySend;

        internal LobbyRecovery(SessionState session, Stopwatch clock, MatchRecoveryState state,
            LobbyRoomState roomState, LobbyChannel channel, Func<bool> openLobby,
            Action closeLobby, Func<Action, string, Action, bool> trySend)
        {
            _session = session;
            _clock = clock;
            _state = state;
            _roomState = roomState;
            _channel = channel;
            _openLobby = openLobby;
            _closeLobby = closeLobby;
            _trySend = trySend;
        }

        internal bool NeedsRebind()
        {
            bool isLobbyMissing = !_channel.IsAvailable;
            bool isRoomMismatched = _roomState.BoundRoomId != _state.Context.RoomId
                || _roomState.CurrentRoom?.MatchId != _state.Context.MatchId;
            bool needsRebind = isLobbyMissing || isRoomMismatched;

            return needsRebind;
        }

        internal void Rebind()
        {
            if (_openLobby())
            {
                int roomId = _state.Context.RoomId.Value;
                _state.LobbyUntil = _clock.ElapsedMilliseconds + RecoveryCoordinator.ReplyMilliseconds;
                void EnterRoom()
                {
                    _channel.EnterLobby(_session.SessionToken, roomId);
                }

                void SendRebind()
                {
                    ConnectionTimeouts.Send(_channel.Channel, EnterRoom);
                }

                _trySend(SendRebind, "revincular la sala", _closeLobby);
            }
        }

        internal void Complete(OperationLobbyRoomResult result)
        {
            if (_clock.ElapsedMilliseconds >= _state.LobbyUntil.Value)
            {
                _closeLobby();
            }
            else
            {
                _state.LobbyUntil = null;
                if (IsMatchingRecoveryLobbyResult(result))
                {
                    _roomState.BoundRoomId = result.Room.RoomId;
                    _roomState.Apply(result.Room, publish: false);
                }
                else
                {
                    _closeLobby();
                    _state.Context = null;
                }
            }
        }

        private bool IsMatchingRecoveryLobbyResult(OperationLobbyRoomResult result)
        {
            bool isMatchingResult = false;
            bool hasValidRoomResult = result != null && result.IsSuccess && result.Room != null;

            if (hasValidRoomResult && _state.Context != null)
            {
                bool isSameRoom = result.Room.RoomId == _state.Context.RoomId;
                bool isSameMatch = result.Room.MatchId == _state.Context.MatchId;
                isMatchingResult = isSameRoom && isSameMatch;
            }

            return isMatchingResult;
        }
    }
}