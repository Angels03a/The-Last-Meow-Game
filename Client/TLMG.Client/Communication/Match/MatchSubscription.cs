using System;
using System.Diagnostics;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchSubscription
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(MatchSubscription));
        private readonly object _eventSender;
        private readonly SessionState _session;
        private readonly LobbyRoomState _roomState;
        private readonly Func<MatchCallback> _createCallback;
        private readonly Action _requestRecovery;
        private readonly Action<string> _handleRejectedSubscription;
        private readonly MatchChannel _channel;
        private readonly MatchState _state;
        private readonly Stopwatch _clock;
        private readonly int _replyMilliseconds;

        internal MatchSubscription(object eventSender, SessionState session, LobbyRoomState roomState,
            MatchChannel channel, MatchState state, Stopwatch clock, int replyMilliseconds,
            Func<MatchCallback> createCallback, Action requestRecovery, Action<string> handleRejectedSubscription)
        {
            _eventSender = eventSender;
            _session = session;
            _roomState = roomState;
            _createCallback = createCallback;
            _requestRecovery = requestRecovery;
            _handleRejectedSubscription = handleRejectedSubscription;
            _channel = channel;
            _state = state;
            _clock = clock;
            _replyMilliseconds = replyMilliseconds;
        }

        internal event EventHandler<ServerEventArgs<MatchView>> MatchViewChanged;

        internal event EventHandler MatchAvailabilityChanged;

        internal bool Subscribe()
        {
            bool wasSubscriptionSent = false;

            bool hasAuthorizedMatch = _session.HasSession && _roomState.CurrentRoom?.MatchId.HasValue == true;

            if (hasAuthorizedMatch)
            {
                if (_state.IsSubscribed || _state.SubscriptionUntil.HasValue)
                {
                    wasSubscriptionSent = true;
                }
                else if (OpenMatchChannel())
                {
                    Guid matchId = _roomState.CurrentRoom.MatchId.Value;
                    _state.BeginSubscription(_clock.ElapsedMilliseconds + _replyMilliseconds);
                    void SendMatchSubscription()
                    {
                        _channel.Operations.SubscribeToMatch(_session.SessionToken, matchId);
                    }

                    bool SendSubscription()
                    {
                        return ConnectionTimeouts.Send(_channel.Channel, SendMatchSubscription);
                    }

                    wasSubscriptionSent = ConnectionSender.TrySendWithResult(
                        SendSubscription, "suscribirse a la partida", Close);
                    if (!wasSubscriptionSent)
                    {
                        _state.ResetSubscription();
                    }
                }
            }

            return wasSubscriptionSent;
        }

        internal void NotifyMatchSubscriptionResult(MatchCallback callback, OperationResult subscriptionResult)
        {
            if (_channel.IsCurrentCallback(callback)
                && _state.IsSubscriptionPending())
            {
                subscriptionResult = OperationResultNormalizer.Normalize(
                    subscriptionResult, ErrorMessageHelper.UnexpectedErrorKey);
                if (subscriptionResult.IsSuccess)
                {
                    _state.AcceptSubscription();
                    ConfirmMatchLink(callback);
                }
                else
                {
                    _handleRejectedSubscription(subscriptionResult.ErrorKey);
                }
            }
        }

        internal void NotifyMatchViewReceived(MatchCallback callback, MatchView matchView)
        {
            bool isForCurrentMatch = _channel.IsCurrentCallback(callback) && matchView != null
                && IsMatchOfCurrentRoom(matchView);

            if (isForCurrentMatch)
            {
                if (_state.IsSubscribed)
                {
                    PublishNewMatchView(matchView);
                }
                else if (_state.BufferView(matchView))
                {
                    ConfirmMatchLink(callback);
                }
            }
        }

        internal void Close()
        {
            bool wasChannelAvailable = _channel.IsAvailable;
            _state.ResetSubscription();
            _channel.Abort();

            if (wasChannelAvailable)
            {
                if (_roomState.CurrentRoom?.MatchId.HasValue == true)
                {
                    _requestRecovery();
                }
                MatchAvailabilityChanged?.Invoke(_eventSender, EventArgs.Empty);
            }
        }

        internal bool CloseIfCurrent(object channel)
        {
            bool isCurrentChannel = _channel.Channel != null && ReferenceEquals(channel, _channel.Channel);

            if (isCurrentChannel)
            {
                _log.Warn("El canal vigente de partida terminó sin que la aplicación lo pidiera.");
                Close();
            }
            else
            {
                _log.Debug("Se ignoró el cierre de un canal de partida que ya no está vigente.");
            }

            return isCurrentChannel;
        }

        private void ConfirmMatchLink(MatchCallback callback)
        {
            MatchView view = _state.ConfirmSubscription();

            if (view != null)
            {
                PublishNewMatchView(view);
                if (_channel.IsCurrentCallback(callback))
                {
                    MatchAvailabilityChanged?.Invoke(_eventSender, EventArgs.Empty);
                }
            }
        }

        private void PublishNewMatchView(MatchView view)
        {
            if (_state.ApplyView(view))
            {
                MatchViewChanged?.Invoke(_eventSender, new ServerEventArgs<MatchView>(view));
            }
        }

        private bool OpenMatchChannel()
        {
            void OpenChannel()
            {
                _channel.Open(_createCallback());
            }

            bool isMatchChannelOpen = _channel.IsAvailable;

            if (!isMatchChannelOpen)
            {
                isMatchChannelOpen = ConnectionSender.TrySend(OpenChannel, "abrir el canal de partida", Close);
                if (!isMatchChannelOpen && _channel.IsAvailable)
                {
                    _channel.Abort();
                }
            }

            return isMatchChannelOpen;
        }

        private bool IsMatchOfCurrentRoom(MatchView matchView)
        {
            return _roomState.CurrentRoom != null && _roomState.CurrentRoom.MatchId == matchView.MatchId;
        }
    }
}