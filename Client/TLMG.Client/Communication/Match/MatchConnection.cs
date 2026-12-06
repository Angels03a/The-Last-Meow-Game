using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchConnection : IMatchConnection
    {
        private readonly SessionState _session;
        private readonly LobbyRoomState _roomState;
        private readonly MatchRecoveryState _recoveryState;
        private readonly MatchRecovery _recovery;
        private readonly MatchChannel _channel;
        private readonly MatchState _state;
        private readonly MatchSubscription _subscription;
        private readonly MatchActionNotifications _notifications;

        internal MatchConnection(SessionState session, LobbyRoomState roomState, MatchRecoveryState recoveryState,
            MatchRecovery recovery, MatchChannel channel, MatchState state,
            MatchSubscription subscription, MatchActionNotifications notifications)
        {
            _session = session;
            _roomState = roomState;
            _recoveryState = recoveryState;
            _recovery = recovery;
            _channel = channel;
            _state = state;
            _subscription = subscription;
            _notifications = notifications;
        }

        public event EventHandler RecoveryStateChanged
        {
            add { _recoveryState.Changed += value; }
            remove { _recoveryState.Changed -= value; }
        }

        public event EventHandler<ServerEventArgs<MatchView>> MatchViewChanged
        {
            add { _subscription.MatchViewChanged += value; }
            remove { _subscription.MatchViewChanged -= value; }
        }

        public event EventHandler<ServerEventArgs<string>> MatchErrorReceived
        {
            add { _notifications.MatchErrorReceived += value; }
            remove { _notifications.MatchErrorReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenCatchResultReceived
        {
            add { _notifications.FugitiveKittenCatchResultReceived += value; }
            remove { _notifications.FugitiveKittenCatchResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenDeadlineResultReceived
        {
            add { _notifications.FugitiveKittenDeadlineResultReceived += value; }
            remove { _notifications.FugitiveKittenDeadlineResultReceived -= value; }
        }

        public event EventHandler MatchAvailabilityChanged
        {
            add { _subscription.MatchAvailabilityChanged += value; }
            remove { _subscription.MatchAvailabilityChanged -= value; }
        }

        public bool IsMatchRecoveryPending { get { return _recoveryState.IsPending; } }

        public bool IsMatchRecoveryExhausted { get { return _recoveryState.IsExhausted; } }

        public bool IsMatchSubscribed { get { return _state.IsSubscribed; } }

        public MatchView CurrentMatchView { get { return _state.CurrentView; } }

        public TimeSpan CurrentMatchViewAge { get { return _state.ViewAge; } }

        public bool CanSendGameplayAction => IsMatchSubscribed && !IsMatchRecoveryBlocked && IsViewOfCurrentRoom;

        private bool IsMatchRecoveryBlocked => IsMatchRecoveryPending || IsMatchRecoveryExhausted;

        private bool IsViewOfCurrentRoom =>
            CurrentMatchView != null && _roomState.CurrentRoom?.MatchId == CurrentMatchView.MatchId;

        public void RetryMatchRecovery()
        {
            _recovery.Retry();
        }

        public bool SubscribeToCurrentMatch()
        {
            bool wasSent = _subscription.Subscribe();

            return wasSent;
        }

        public bool TryCatchFugitiveKitten()
        {
            bool wasSent = false;

            if (_channel.IsAvailable && IsMatchSubscribed)
            {
                void SendKittenCatch()
                {
                    _channel.Operations.TryCatchFugitiveKitten(_session.SessionToken);
                }

                wasSent = ConnectionSender.TrySend(SendKittenCatch,
                    "intentar atrapar al gatito", _subscription.Close);
            }

            return wasSent;
        }

        public bool CheckFugitiveKittenDeadline()
        {
            bool wasSent = false;

            if (_channel.IsAvailable && IsMatchSubscribed)
            {
                void SendKittenDeadlineCheck()
                {
                    _channel.Operations.CheckFugitiveKittenDeadline(_session.SessionToken);
                }

                wasSent = ConnectionSender.TrySend(SendKittenDeadlineCheck,
                    "comprobar el gatito", _subscription.Close);
            }

            return wasSent;
        }

        public bool PlaceCard(MatchCardKind cardKind)
        {
            bool wasCardSent = false;

            if (_channel.IsAvailable && CanSendGameplayAction)
            {
                void SendCard()
                {
                    _channel.Operations.PlaceCard(_session.SessionToken, cardKind);
                }

                wasCardSent = ConnectionSender.TrySend(SendCard,
                    "colocar una carta", _subscription.Close);
            }

            return wasCardSent;
        }

        public bool PlaceBet(int betValue)
        {
            bool wasSent = false;

            if (_channel.IsAvailable && CanSendGameplayAction)
            {
                void SendBet()
                {
                    _channel.Operations.PlaceBet(_session.SessionToken, betValue);
                }

                wasSent = ConnectionSender.TrySend(SendBet,
                    "apostar", _subscription.Close);
            }

            return wasSent;
        }

        public bool WithdrawFromBet()
        {
            bool wasSent = false;

            if (_channel.IsAvailable && CanSendGameplayAction)
            {
                void SendWithdrawal()
                {
                    _channel.Operations.WithdrawFromBet(_session.SessionToken);
                }

                wasSent = ConnectionSender.TrySend(SendWithdrawal,
                    "retirarse de la apuesta", _subscription.Close);
            }

            return wasSent;
        }

        public bool RevealCard(int pileOwnerUserId)
        {
            bool wasSent = false;

            if (_channel.IsAvailable && CanSendGameplayAction)
            {
                void SendReveal()
                {
                    _channel.Operations.RevealCard(_session.SessionToken, pileOwnerUserId);
                }

                wasSent = ConnectionSender.TrySend(SendReveal,
                    "revelar una carta", _subscription.Close);
            }

            return wasSent;
        }

        public bool ChoosePunishmentCard(int cardIndex)
        {
            bool wasSent = false;

            if (_channel.IsAvailable && CanSendGameplayAction)
            {
                void SendPunishmentChoice()
                {
                    _channel.Operations.ChoosePunishmentCard(_session.SessionToken, cardIndex);
                }

                wasSent = ConnectionSender.TrySend(SendPunishmentChoice,
                    "elegir una carta", _subscription.Close);
            }

            return wasSent;
        }
    }
}