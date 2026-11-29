using System;
using System.Diagnostics;
using System.ServiceModel;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{

    internal sealed partial class ServerConnectionManager : IMatchConnection
    {
        private const string NotInMatchErrorKey = "Match_NotInMatchError";
        private readonly MatchChannel _matchChannel;
        private long? _matchSubscriptionUntil;
        private bool _matchSubscriptionAccepted;
        private MatchView _pendingMatchView;
        private readonly Stopwatch _matchViewAge = new Stopwatch();

        public event EventHandler<ServerEventArgs<MatchView>> MatchViewChanged;

        public event EventHandler<ServerEventArgs<string>> MatchErrorReceived;

        public event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenCatchResultReceived;

        public event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenDeadlineResultReceived;

        public event EventHandler MatchAvailabilityChanged;

        public bool IsMatchSubscribed { get; private set; }

        public bool CanSendGameplayAction => IsMatchSubscribed
            && !IsMatchRecoveryPending
            && !IsMatchRecoveryExhausted
            && CurrentMatchView != null
            && CurrentRoom?.MatchId == CurrentMatchView.MatchId;

        public MatchView CurrentMatchView { get; private set; }

        public TimeSpan CurrentMatchViewAge => _matchViewAge.Elapsed;

        public bool SubscribeToCurrentMatch()
        {
            bool wasSubscriptionSent = false;

            if (HasAuthorizedMatch())
            {
                if (IsMatchSubscribed || _matchSubscriptionUntil.HasValue)
                {
                    wasSubscriptionSent = true;
                }
                else if (OpenMatchChannel())
                {
                    Guid matchId = CurrentRoom.MatchId.Value;
                    _matchSubscriptionUntil = _heartbeatClock.ElapsedMilliseconds + RecoveryReplyMilliseconds;
                    void Subscribe()
                    {
                        _matchChannel.Client.SubscribeToMatch(_sessionToken, matchId);
                    }

                    void SendSubscription()
                    {
                        SendConnectionRequest(_matchChannel.Channel, Subscribe);
                    }

                    wasSubscriptionSent = TrySendToMatchChannel(SendSubscription, "suscribirse a la partida");
                }
            }

            return wasSubscriptionSent;
        }

        public bool TryCatchFugitiveKitten()
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && IsMatchSubscribed)
            {
                void SendKittenCatch()
                {
                    _matchChannel.Client.TryCatchFugitiveKitten(_sessionToken);
                }

                wasSent = TrySendToMatchChannel(SendKittenCatch,
                    "intentar atrapar al gatito");
            }

            return wasSent;
        }

        public bool CheckFugitiveKittenDeadline()
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && IsMatchSubscribed)
            {
                void SendKittenDeadlineCheck()
                {
                    _matchChannel.Client.CheckFugitiveKittenDeadline(_sessionToken);
                }

                wasSent = TrySendToMatchChannel(SendKittenDeadlineCheck,
                    "comprobar el gatito");
            }

            return wasSent;
        }

        public bool PlaceCard(MatchCardKind cardKind)
        {
            bool wasCardSent = false;

            if (_matchChannel.IsAvailable && CanSendGameplayAction)
            {
                void SendCard()
                {
                    _matchChannel.Client.PlaceCard(_sessionToken, cardKind);
                }

                wasCardSent = TrySendToMatchChannel(SendCard,
                    "colocar una carta");
            }

            return wasCardSent;
        }

        public bool PlaceBet(int betValue)
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && CanSendGameplayAction)
            {
                void SendBet()
                {
                    _matchChannel.Client.PlaceBet(_sessionToken, betValue);
                }

                wasSent = TrySendToMatchChannel(SendBet,
                    "apostar");
            }

            return wasSent;
        }

        public bool WithdrawFromBet()
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && CanSendGameplayAction)
            {
                void SendWithdrawal()
                {
                    _matchChannel.Client.WithdrawFromBet(_sessionToken);
                }

                wasSent = TrySendToMatchChannel(SendWithdrawal,
                    "retirarse de la apuesta");
            }

            return wasSent;
        }

        public bool RevealCard(int pileOwnerUserId)
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && CanSendGameplayAction)
            {
                void SendReveal()
                {
                    _matchChannel.Client.RevealCard(_sessionToken, pileOwnerUserId);
                }

                wasSent = TrySendToMatchChannel(SendReveal,
                    "revelar una carta");
            }

            return wasSent;
        }

        public bool ChoosePunishmentCard(int cardIndex)
        {
            bool wasSent = false;

            if (_matchChannel.IsAvailable && CanSendGameplayAction)
            {
                void SendPunishmentChoice()
                {
                    _matchChannel.Client.ChoosePunishmentCard(_sessionToken, cardIndex);
                }

                wasSent = TrySendToMatchChannel(SendPunishmentChoice,
                    "elegir una carta");
            }

            return wasSent;
        }

        internal void NotifyMatchSubscriptionResult(MatchCallback callback, OperationResult subscriptionResult)
        {
            if (IsCurrentMatchCallback(callback) && IsMatchSubscriptionPending())
            {
                subscriptionResult = NormalizeOperationResult(subscriptionResult);
                if (subscriptionResult.IsSuccess)
                {
                    _matchSubscriptionAccepted = true;
                    ConfirmMatchLink(callback);
                }
                else
                {
                    HandleRejectedMatchSubscription(subscriptionResult.ErrorKey);
                }
            }
        }

        internal void NotifyMatchActionResult(MatchActionCallback callback, OperationResult actionResult)
        {
            if (IsCurrentMatchCallback(callback))
            {
                actionResult = NormalizeOperationResult(actionResult);
                if (!actionResult.IsSuccess)
                {
                    MatchErrorReceived?.Invoke(this, new ServerEventArgs<string>(actionResult.ErrorKey));
                }
            }
        }

        internal void NotifyFugitiveKittenResult(MatchCallback callback, OperationResult result, bool isCatch)
        {
            if (IsCurrentMatchCallback(callback))
            {
                result = NormalizeOperationResult(result);
                ServerEventArgs<OperationResult> eventArgs = new ServerEventArgs<OperationResult>(result);
                if (isCatch)
                {
                    FugitiveKittenCatchResultReceived?.Invoke(this, eventArgs);
                }
                else
                {
                    FugitiveKittenDeadlineResultReceived?.Invoke(this, eventArgs);
                }
                NotifyMatchActionResult(callback, result);
            }
        }

        internal void NotifyMatchViewReceived(MatchCallback callback, MatchView matchView)
        {
            if (IsMatchViewForCurrentMatch(callback, matchView))
            {
                if (IsMatchSubscribed)
                {
                    PublishNewMatchView(matchView);
                }
                else if (ShouldBufferPendingMatchView(matchView))
                {
                    _pendingMatchView = matchView;
                    ConfirmMatchLink(callback);
                }
            }
        }

        private bool HasAuthorizedMatch()
        {
            bool hasRoomWithMatch = CurrentRoom != null && CurrentRoom.MatchId.HasValue;
            bool hasAuthorizedMatch = HasSession && hasRoomWithMatch;

            return hasAuthorizedMatch;
        }

        private void HandleRejectedMatchSubscription(string errorKey)
        {
            CloseMatchChannel();
            if (errorKey == NotInMatchErrorKey)
            {
                EndRecoveryContext();
            }
            else
            {
                if (errorKey == InvalidSessionErrorKey)
                {
                    _recoveryContext = null;
                }
                MatchErrorReceived?.Invoke(this, new ServerEventArgs<string>(errorKey));
            }
        }

        private bool IsMatchViewForCurrentMatch(MatchCallback callback, MatchView matchView)
        {
            bool isForCurrentMatch = false;
            bool hasValidCallbackAndView = IsCurrentMatchCallback(callback) && matchView != null;

            if (hasValidCallbackAndView && CurrentRoom != null)
            {
                isForCurrentMatch = CurrentRoom.MatchId == matchView.MatchId;
            }

            return isForCurrentMatch;
        }

        private bool ShouldBufferPendingMatchView(MatchView matchView)
        {
            bool isVersionCompatible = CurrentMatchView == null
                || matchView.Version >= CurrentMatchView.Version;
            bool isNewerThanPending = MatchViewVersionHelper.ShouldDisplay(_pendingMatchView, matchView);
            bool shouldBuffer = IsMatchSubscriptionPending() && isVersionCompatible && isNewerThanPending;

            return shouldBuffer;
        }

        private bool IsMatchSubscriptionPending()
        {
            bool isPending = _matchSubscriptionUntil.HasValue
                && _heartbeatClock.ElapsedMilliseconds < _matchSubscriptionUntil.Value;

            return isPending;
        }

        private void ConfirmMatchLink(MatchCallback callback)
        {
            if (_matchSubscriptionAccepted && _pendingMatchView != null)
            {
                MatchView view = _pendingMatchView;
                _pendingMatchView = null;
                _matchSubscriptionUntil = null;
                IsMatchSubscribed = true;
                PublishNewMatchView(view);
                if (IsCurrentMatchCallback(callback))
                {
                    MatchAvailabilityChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        private void PublishNewMatchView(MatchView view)
        {
            if (MatchViewVersionHelper.ShouldDisplay(CurrentMatchView, view))
            {
                CurrentMatchView = view;
                _matchViewAge.Restart();
                MatchViewChanged?.Invoke(this, new ServerEventArgs<MatchView>(view));
            }
        }

        private bool IsCurrentMatchCallback(MatchActionCallback callback)
        {
            bool isCurrentCallback = ReferenceEquals(callback, _matchChannel.Callback) && _matchChannel.IsAvailable;

            return isCurrentCallback;
        }

        private bool OpenMatchChannel()
        {
            void OpenChannel()
            {
                _matchChannel.Open(new MatchCallback(this));
            }

            bool isMatchChannelOpen = _matchChannel.IsAvailable;

            if (!isMatchChannelOpen)
            {
                isMatchChannelOpen = TrySendToMatchChannel(OpenChannel, "abrir el canal de partida");
            }

            return isMatchChannelOpen;
        }

        private bool TrySendToMatchChannel(Action sendOperation, string operationDescription)
        {
            bool wasSent = TrySend(sendOperation, operationDescription, CloseMatchChannel);

            return wasSent;
        }

        private void CloseMatchChannel()
        {
            bool hadClient = _matchChannel.IsAvailable;
            IsMatchSubscribed = false;
            _matchSubscriptionUntil = null;
            _matchSubscriptionAccepted = false;
            _pendingMatchView = null;
            _matchChannel.Abort();

            if (hadClient)
            {
                if (CurrentRoom?.MatchId.HasValue == true)
                {
                    RequestRecovery();
                }
                MatchAvailabilityChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnMatchChannelEnded(object sender, EventArgs eventArguments)
        {
            void CloseEndedChannel()
            {
                CloseMatchChannelIfCurrent(sender);
            }

            RunOnInterface(CloseEndedChannel);
        }

        private void CloseMatchChannelIfCurrent(object channel)
        {
            if (_matchChannel.Channel != null && ReferenceEquals(channel, _matchChannel.Channel))
            {
                CommunicationState channelState = ((ICommunicationObject)channel).State;
                _log.WarnFormat(
                    "El canal de partida terminó sin que la aplicación lo pidiera. Estado: {0}.",
                    channelState);
                CloseMatchChannel();
            }
        }
    }
}