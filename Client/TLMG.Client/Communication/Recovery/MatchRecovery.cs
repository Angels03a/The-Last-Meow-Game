using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchRecovery
    {
        private const string NotInMatchErrorKey = "Match_NotInMatchError";
        private const int RecoveryWindowMilliseconds = 12000;
        private readonly SessionState _session;
        private readonly Stopwatch _clock;
        private readonly MatchRecoveryState _state;
        private readonly LobbyRoomState _roomState;
        private readonly MatchState _matchState;
        private readonly MatchSubscription _matchSubscription;
        private readonly LobbyRecovery _lobbyRecovery;
        private readonly RecoveryContextConnection _contextConnection;
        private readonly Action _clearRoom;
        private readonly Action _disconnectAndNotify;
        private readonly Action<string> _publishMatchError;

        internal MatchRecovery(SessionState session, Stopwatch clock, MatchRecoveryState state,
            LobbyRoomState roomState, MatchState matchState,
            MatchSubscription matchSubscription, LobbyRecovery lobbyRecovery,
            RecoveryContextConnection contextConnection, Action clearRoom,
            Action disconnectAndNotify, Action<string> publishMatchError)
        {
            _session = session;
            _clock = clock;
            _state = state;
            _roomState = roomState;
            _matchState = matchState;
            _matchSubscription = matchSubscription;
            _lobbyRecovery = lobbyRecovery;
            _contextConnection = contextConnection;
            _clearRoom = clearRoom;
            _disconnectAndNotify = disconnectAndNotify;
            _publishMatchError = publishMatchError;
        }

        internal void Retry()
        {
            if (_session.HasSession && _state.IsExhausted)
            {
                _state.IsExhausted = false;
                Request();
            }
        }

        internal void Request()
        {
            bool canStartRecovery = _session.HasSession && !_state.IsPending;

            if (canStartRecovery && !_state.IsExhausted)
            {
                _state.Begin(_clock.ElapsedMilliseconds + RecoveryWindowMilliseconds);
            }
        }

        internal void HandleRejectedSubscription(string errorKey)
        {
            _matchSubscription.Close();
            if (errorKey == NotInMatchErrorKey)
            {
                EndContext();
            }
            else
            {
                if (errorKey == SessionState.InvalidSessionErrorKey)
                {
                    _state.Context = null;
                }
                _publishMatchError(errorKey);
            }
        }

        internal void Discover(bool isEndNotificationRequested = true)
        {
            SessionRecovery context = _contextConnection.GetRecoveryContext();
            if (!context.IsSuccess && context.ErrorKey == SessionState.InvalidSessionErrorKey)
            {
                _disconnectAndNotify();
            }
            else if (context.IsSuccess)
            {
                if (!context.RoomId.HasValue || !context.MatchId.HasValue)
                {
                    EndContext(isEndNotificationRequested);
                }
                else
                {
                    _state.Context = context;
                }
            }
        }

        private void EndContext(bool isEndNotificationRequested = true)
        {
            if (_roomState.CurrentRoom?.MatchId.HasValue == true)
            {
                _clearRoom();
            }
            _state.Cancel();
            if (isEndNotificationRequested)
            {
                _state.NotifyContextEnded();
            }
        }

        internal bool Advance()
        {
            bool hasAdvanced = false;

            if (_state.Context == null)
            {
                Discover();
                hasAdvanced = true;
            }
            else if (!IsMatchRecoveryStepInFlight())
            {
                if (_lobbyRecovery.NeedsRebind())
                {
                    _lobbyRecovery.Rebind();
                    hasAdvanced = true;
                }
                else if (!_matchState.IsSubscribed)
                {
                    _matchSubscription.Subscribe();
                    hasAdvanced = true;
                }
                else
                {
                    _state.Complete(_matchState.CurrentView);
                }
            }

            return hasAdvanced;
        }

        private bool IsMatchRecoveryStepInFlight()
        {
            bool hasPendingChannelTimeout = _state.LobbyUntil.HasValue || _matchState.SubscriptionUntil.HasValue;
            bool isInFlight = hasPendingChannelTimeout || _roomState.EnteringRoomId.HasValue;

            return isInFlight;
        }

        internal bool IsLinkBound()
        {
            bool isLobbyBound = !_lobbyRecovery.NeedsRebind();
            bool isMatchBound = _matchState.IsSubscribed
                && _matchState.CurrentView?.MatchId == _state.Context.MatchId;
            bool isBound = isLobbyBound && isMatchBound;

            return isBound;
        }
    }
}