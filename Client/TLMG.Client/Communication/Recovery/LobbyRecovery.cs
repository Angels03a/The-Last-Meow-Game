using System;
using System.Diagnostics;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyRecovery
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyRecovery));
        private readonly SessionState _session;
        private readonly Stopwatch _clock;
        private readonly MatchRecoveryState _state;
        private readonly LobbyRoomState _roomState;
        private readonly LobbyChannel _channel;
        private readonly Func<bool> _openLobby;
        private readonly Action _closeLobby;

        internal LobbyRecovery(SessionState session, Stopwatch clock, MatchRecoveryState state,
            LobbyRoomState roomState, LobbyChannel channel, Func<bool> openLobby,
            Action closeLobby)
        {
            _session = session;
            _clock = clock;
            _state = state;
            _roomState = roomState;
            _channel = channel;
            _openLobby = openLobby;
            _closeLobby = closeLobby;
        }

        internal bool NeedsRebind()
        {
            bool isLobbyMissing = !_channel.IsAvailable;
            bool isRoomMismatched = _roomState.BoundRoomId != _state.Context.RoomId
                || _roomState.CurrentRoom?.MatchId != _state.Context.MatchId;
            bool isRebindRequired = isLobbyMissing || isRoomMismatched;

            return isRebindRequired;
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

                bool SendRebind()
                {
                    return ConnectionTimeouts.Send(_channel.Channel, EnterRoom);
                }

                if (!ConnectionSender.TrySendWithResult(SendRebind, "revincular la sala", _closeLobby))
                {
                    _state.LobbyUntil = null;
                }
            }
        }

        internal void Complete(LobbyRoomTransition result)
        {
            if (!_state.LobbyUntil.HasValue)
            {
                _log.Info("Se descartó una confirmación de sala de recuperación sin revinculación pendiente.");
            }
            else if (_clock.ElapsedMilliseconds >= _state.LobbyUntil.Value)
            {
                _closeLobby();
            }
            else
            {
                _state.LobbyUntil = null;
                if (IsMatchingRecoveryLobbyResult(result))
                {
                    _roomState.BoundRoomId = result.Room.RoomId;
                    _roomState.Apply(result.Room, isPublicationRequested: false);
                }
                else
                {
                    _closeLobby();
                    _state.Context = null;
                }
            }
        }

        private bool IsMatchingRecoveryLobbyResult(LobbyRoomTransition result)
        {
            bool isMatchingResult = false;
            bool isSuccessfulResult = result != null && result.IsSuccess;
            bool hasValidRoomResult = isSuccessfulResult && result.Room != null;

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