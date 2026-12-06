using System;

namespace TLMG.Client.Communication
{
    internal sealed class RecoveryCoordinator
    {
        internal const int ReplyMilliseconds = 2000;
        private const int SecondaryRecoveryAttemptLimit = 3;
        private const long NoScheduledRecovery = 0;

        private readonly SessionState _session;
        private readonly MatchRecoveryState _state;
        private readonly MatchRecovery _matchRecovery;
        private readonly ServerRecovery _serverRecovery;
        private readonly MatchState _matchState;
        private readonly MatchSubscription _matchSubscription;
        private readonly LobbyRoomState _roomState;
        private readonly FriendsSubscription _friendsSubscription;
        private readonly ChatChannel _chatChannel;
        private readonly ChatConnection _chatConnection;
        private readonly HeartbeatMonitor _heartbeatMonitor;
        private readonly RoomInvitationConnection _invitations;
        private readonly Action _closeLobby;

        internal RecoveryCoordinator(SessionState session, MatchRecoveryState state, MatchRecovery matchRecovery,
            ServerRecovery serverRecovery, MatchState matchState, MatchSubscription matchSubscription,
            LobbyRoomState roomState, FriendsSubscription friendsSubscription, ChatChannel chatChannel,
            ChatConnection chatConnection, HeartbeatMonitor heartbeatMonitor, RoomInvitationConnection invitations,
            Action closeLobby)
        {
            _session = session;
            _state = state;
            _matchRecovery = matchRecovery;
            _serverRecovery = serverRecovery;
            _matchState = matchState;
            _matchSubscription = matchSubscription;
            _roomState = roomState;
            _friendsSubscription = friendsSubscription;
            _chatChannel = chatChannel;
            _chatConnection = chatConnection;
            _heartbeatMonitor = heartbeatMonitor;
            _invitations = invitations;
            _closeLobby = closeLobby;
        }

        internal long NextStepAt { get; set; }

        internal void Reset()
        {
            _state.Cancel();
            _serverRecovery.Reset();
            NextStepAt = NoScheduledRecovery;
            _roomState.BoundRoomId = null;
            _friendsSubscription.ResetRecovery();
            _chatConnection.ResetRecovery();
        }

        internal bool Advance(long now)
        {
            bool hasAdvanced = false;

            CloseExpiredSubscriptionChannels(now);

            if (_serverRecovery.Advance(now))
            {
                hasAdvanced = true;
            }
            else if (_state.Until.HasValue && now >= _state.Until.Value)
            {
                hasAdvanced = HandleExpiredRecoveryWindow();
            }
            else if (now >= _heartbeatMonitor.NextSendAt && now >= NextStepAt)
            {
                hasAdvanced = AdvanceScheduledRecoveryStep();
            }

            return hasAdvanced;
        }

        private void CloseExpiredSubscriptionChannels(long now)
        {
            CloseExpiredPrimaryRecoveryChannels(now);
            CloseExpiredSecondaryChannels(now);

            if (_roomState.RoomEntryUntil.HasValue && now >= _roomState.RoomEntryUntil.Value)
            {
                _closeLobby();
            }

            _invitations.CloseIfExpired(now);
        }

        private void CloseExpiredPrimaryRecoveryChannels(long now)
        {
            if (_matchState.SubscriptionUntil.HasValue && now >= _matchState.SubscriptionUntil.Value)
            {
                _matchSubscription.Close();
            }
            if (_state.LobbyUntil.HasValue && now >= _state.LobbyUntil.Value)
            {
                _closeLobby();
                _state.Context = null;
            }
        }

        private void CloseExpiredSecondaryChannels(long now)
        {
            _friendsSubscription.CloseIfExpired(now);
            if (_chatConnection.SubscriptionUntil.HasValue && now >= _chatConnection.SubscriptionUntil.Value)
            {
                _chatConnection.Close();
            }
        }

        private bool HandleExpiredRecoveryWindow()
        {
            bool hasAdvanced;

            if (IsReadyToFinalizeExpiredRecovery())
            {
                hasAdvanced = _matchRecovery.Advance();
            }
            else
            {
                ResetPendingRecoveryChannels();
                _serverRecovery.RequestVerification();
                _state.MarkExhaustedIfPending();
                hasAdvanced = true;
            }

            return hasAdvanced;
        }

        private bool IsReadyToFinalizeExpiredRecovery()
        {
            bool isIdleWithContext = _state.Context != null && HasNoPendingRecoveryWork();
            bool isReady = isIdleWithContext && _matchRecovery.IsLinkBound();

            return isReady;
        }

        private void ResetPendingRecoveryChannels()
        {
            if (_state.LobbyUntil.HasValue)
            {
                _closeLobby();
            }
            if (_matchState.SubscriptionUntil.HasValue)
            {
                _matchSubscription.Close();
            }
        }

        private bool AdvanceScheduledRecoveryStep()
        {
            bool hasAdvanced = false;

            if (_state.IsPending && _state.Context == null)
            {
                _serverRecovery.RequestVerification();
                hasAdvanced = true;
            }
            else if (_state.IsPending)
            {
                hasAdvanced = _matchRecovery.Advance();
            }
            else if (_friendsSubscription.TryRecover())
            {
                hasAdvanced = true;
            }
            else if (CanAdvanceChatRecovery())
            {
                _chatConnection.RecoveryAttempts++;
                _chatConnection.Open(ReplyMilliseconds);
                hasAdvanced = true;
            }

            return hasAdvanced;
        }

        private bool CanAdvanceChatRecovery()
        {
            bool canAdvance = _session.HasRegisteredSession && _roomState.CurrentRoom != null;

            if (canAdvance)
            {
                canAdvance = !_chatChannel.IsAvailable
                    && _chatConnection.RecoveryAttempts < SecondaryRecoveryAttemptLimit;
            }

            return canAdvance;
        }

        private bool HasNoPendingRecoveryWork()
        {
            return HasNoLobbyOrMatchWait() && !_roomState.EnteringRoomId.HasValue;
        }

        private bool HasNoLobbyOrMatchWait()
        {
            return !_state.LobbyUntil.HasValue && !_matchState.SubscriptionUntil.HasValue;
        }
    }
}