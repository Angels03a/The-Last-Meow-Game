using System;
using System.Diagnostics;
using System.ServiceModel;

using log4net;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchSubscription
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(MatchSubscription));
        private readonly ServerConnectionManager _connection;
        private readonly MatchChannel _channel;
        private readonly MatchState _state;
        private readonly Stopwatch _clock;
        private readonly int _replyMilliseconds;

        internal MatchSubscription(ServerConnectionManager connection, MatchChannel channel, MatchState state,
            Stopwatch clock, int replyMilliseconds)
        {
            _connection = connection;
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

            bool hasAuthorizedMatch = _connection.HasSession && _connection.CurrentRoom?.MatchId.HasValue == true;

            if (hasAuthorizedMatch)
            {
                if (_state.IsSubscribed || _state.SubscriptionUntil.HasValue)
                {
                    wasSubscriptionSent = true;
                }
                else if (OpenMatchChannel())
                {
                    Guid matchId = _connection.CurrentRoom.MatchId.Value;
                    _state.BeginSubscription(_clock.ElapsedMilliseconds + _replyMilliseconds);
                    void SendMatchSubscription()
                    {
                        _channel.Operations.SubscribeToMatch(_connection.SessionToken, matchId);
                    }

                    void SendSubscription()
                    {
                        ServerConnectionManager.SendConnectionRequest(_channel.Channel, SendMatchSubscription);
                    }

                    wasSubscriptionSent = _connection.TrySend(
                        SendSubscription, "suscribirse a la partida", Close);
                }
            }

            return wasSubscriptionSent;
        }

        internal void NotifyMatchSubscriptionResult(MatchCallback callback, OperationResult subscriptionResult)
        {
            if (_channel.IsCurrentCallback(callback)
                && _state.IsSubscriptionPending())
            {
                subscriptionResult = ServerConnectionManager.NormalizeOperationResult(subscriptionResult);
                if (subscriptionResult.IsSuccess)
                {
                    _state.AcceptSubscription();
                    ConfirmMatchLink(callback);
                }
                else
                {
                    _connection.HandleRejectedMatchSubscription(subscriptionResult.ErrorKey);
                }
            }
        }

        internal void NotifyMatchViewReceived(MatchCallback callback, MatchView matchView)
        {
            bool isForCurrentMatch = _channel.IsCurrentCallback(callback) && matchView != null
                && _connection.CurrentRoom != null && _connection.CurrentRoom.MatchId == matchView.MatchId;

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

        private void ConfirmMatchLink(MatchCallback callback)
        {
            MatchView view = _state.ConfirmSubscription();

            if (view != null)
            {
                PublishNewMatchView(view);
                if (_channel.IsCurrentCallback(callback))
                {
                    MatchAvailabilityChanged?.Invoke(_connection, EventArgs.Empty);
                }
            }
        }

        private void PublishNewMatchView(MatchView view)
        {
            if (_state.ApplyView(view))
            {
                MatchViewChanged?.Invoke(_connection, new ServerEventArgs<MatchView>(view));
            }
        }

        private bool OpenMatchChannel()
        {
            void OpenChannel()
            {
                _channel.Open(new MatchCallback(_connection));
            }

            bool isMatchChannelOpen = _channel.IsAvailable;

            if (!isMatchChannelOpen)
            {
                isMatchChannelOpen = _connection.TrySend(OpenChannel, "abrir el canal de partida", Close);
            }

            return isMatchChannelOpen;
        }

        internal void Close()
        {
            bool hadClient = _channel.IsAvailable;
            _state.ResetSubscription();
            _channel.Abort();

            if (hadClient)
            {
                if (_connection.CurrentRoom?.MatchId.HasValue == true)
                {
                    _connection.RequestRecovery();
                }
                MatchAvailabilityChanged?.Invoke(_connection, EventArgs.Empty);
            }
        }

        internal void CloseIfCurrent(object channel)
        {
            if (_channel.Channel != null && ReferenceEquals(channel, _channel.Channel))
            {
                CommunicationState channelState = ((ICommunicationObject)channel).State;
                _log.WarnFormat(
                    "El canal de partida terminó sin que la aplicación lo pidiera. Estado: {0}.",
                    channelState);
                Close();
            }
        }
    }
}