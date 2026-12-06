using System;
using System.Diagnostics;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchRecovery
    {
        private const string NotInMatchErrorKey = "Match_NotInMatchError";
        private const int RecoveryWindowMilliseconds = 12000;
        private static readonly ILog _log = LogManager.GetLogger(typeof(MatchRecovery));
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

        internal bool IsRestorePending
        {
            get { return _state.IsPending || _state.IsExhausted; }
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
                ApplyContext(context, isEndNotificationRequested);
            }
        }

        internal void ApplyDiscoveredContext(SessionRecovery context, bool isIncidentOpen, long firstWindowEnd)
        {
            bool isMatchRequired = RequiresMatchRestoration(isIncidentOpen);
            bool isRecoveryExpired = isIncidentOpen && _clock.ElapsedMilliseconds >= firstWindowEnd;
            bool isExhaustedAfterIncident = !isIncidentOpen && _state.IsExhausted;
            if (isMatchRequired && (isRecoveryExpired || isExhaustedAfterIncident))
            {
                EndContext();
            }
            else if (isMatchRequired)
            {
                RestoreAuthorizedContext(context, isIncidentOpen, firstWindowEnd);
            }
            else if (context.MatchId.HasValue && _roomState.CurrentRoom?.MatchId != context.MatchId)
            {
                _log.Info("El servidor informa una partida sin contexto local activo; no se reabrirá automáticamente.");
            }
        }

        internal bool TryAbandonUnrecoveredMatch(bool isRestoring)
        {
            bool isRecoveringMatch = _state.IsPending || _state.IsExhausted;
            bool hasMatchContext = _roomState.CurrentRoom?.MatchId.HasValue == true;
            bool isMatchFinished = _matchState.CurrentView?.Phase == MatchRoundPhase.MatchFinished;
            bool isNotRestored = !isRestoring || !_matchState.IsSubscribed;
            bool hasUnverifiedMatch = hasMatchContext && isNotRestored;
            bool canAbandon = (isRecoveringMatch || hasUnverifiedMatch) && !isMatchFinished;

            if (canAbandon)
            {
                EndContext();
            }

            return canAbandon;
        }

        internal bool Advance()
        {
            bool hasAdvanced = false;

            if (_state.Context != null && !IsMatchRecoveryStepInFlight())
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
                else if (IsLinkBound())
                {
                    _state.Complete(_matchState.CurrentView);
                }
            }

            return hasAdvanced;
        }

        internal bool IsLinkBound()
        {
            bool isLobbyBound = !_lobbyRecovery.NeedsRebind();
            bool isMatchBound = _matchState.IsSubscribed
                && _matchState.CurrentView?.MatchId == _state.Context.MatchId;
            bool isBound = isLobbyBound && isMatchBound;

            return isBound;
        }

        private bool RequiresMatchRestoration(bool isIncidentOpen)
        {
            bool hasLocalMatch = _roomState.CurrentRoom?.MatchId.HasValue == true;
            bool isOpenMatchIncident = isIncidentOpen && hasLocalMatch
                && _matchState.CurrentView?.Phase != MatchRoundPhase.MatchFinished;
            bool requiresMatch = IsRestorePending || isOpenMatchIncident;

            return requiresMatch;
        }

        private static bool HasIncompleteContext(SessionRecovery context)
        {
            return !context.RoomId.HasValue || !context.MatchId.HasValue;
        }

        private static bool IsContextOfAnotherMatch(Guid? localMatchId, SessionRecovery context)
        {
            return localMatchId.HasValue && localMatchId != context.MatchId;
        }

        private void RestoreAuthorizedContext(SessionRecovery context, bool isIncidentOpen, long firstWindowEnd)
        {
            Guid? localMatchId = _roomState.CurrentRoom?.MatchId;
            if (HasIncompleteContext(context) || IsContextOfAnotherMatch(localMatchId, context))
            {
                EndContext();
            }
            else
            {
                if (isIncidentOpen)
                {
                    _matchSubscription.Close();
                    _state.IsExhausted = false;
                    _state.Begin(firstWindowEnd);
                }
                _state.Context = context;
            }
        }

        private void ApplyContext(SessionRecovery context, bool isEndNotificationRequested)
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

        private void EndContext(bool isEndNotificationRequested = true)
        {
            if (_roomState.CurrentRoom?.MatchId.HasValue == true || _state.LobbyUntil.HasValue)
            {
                _clearRoom();
            }
            _state.Cancel();
            if (isEndNotificationRequested)
            {
                _state.NotifyContextEnded();
            }
        }

        private bool IsMatchRecoveryStepInFlight()
        {
            bool hasPendingChannelTimeout = _state.LobbyUntil.HasValue || _matchState.SubscriptionUntil.HasValue;
            bool isInFlight = hasPendingChannelTimeout || _roomState.EnteringRoomId.HasValue;

            return isInFlight;
        }
    }
}