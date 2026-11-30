using System;

namespace TLMG.Client.Communication
{
    internal sealed class RecoveryCoordinator
    {
        internal const int ReplyMilliseconds = 2000;
        private const int SecondaryRecoveryAttemptLimit = 3;
        private const int NoRecoveryAttempts = 0;
        private const long NoScheduledRecovery = 0;

        private readonly SessionState _session;
        private readonly MatchRecoveryState _state;
        private readonly MatchRecovery _matchRecovery;
        private readonly MatchState _matchState;
        private readonly MatchSubscription _matchSubscription;
        private readonly LobbyRoomState _roomState;
        private readonly FriendsChannel _friendsChannel;
        private readonly ChatChannel _chatChannel;
        private readonly ChatConnection _chatConnection;
        private readonly HeartbeatMonitor _heartbeatMonitor;
        private readonly Func<long?> _getInvitationDeadline;
        private readonly Func<bool> _openFriends;
        private readonly Action _closeFriends;
        private readonly Action _closeLobby;

        internal RecoveryCoordinator(SessionState session, MatchRecoveryState state, MatchRecovery matchRecovery,
            MatchState matchState, MatchSubscription matchSubscription, LobbyRoomState roomState,
            FriendsChannel friendsChannel, ChatChannel chatChannel, ChatConnection chatConnection,
            HeartbeatMonitor heartbeatMonitor, Func<long?> getInvitationDeadline, Func<bool> openFriends,
            Action closeFriends, Action closeLobby)
        {
            _session = session;
            _state = state;
            _matchRecovery = matchRecovery;
            _matchState = matchState;
            _matchSubscription = matchSubscription;
            _roomState = roomState;
            _friendsChannel = friendsChannel;
            _chatChannel = chatChannel;
            _chatConnection = chatConnection;
            _heartbeatMonitor = heartbeatMonitor;
            _getInvitationDeadline = getInvitationDeadline;
            _openFriends = openFriends;
            _closeFriends = closeFriends;
            _closeLobby = closeLobby;
        }

        internal long NextStepAt { get; set; }
        internal long? FriendsSubscriptionUntil { get; set; }
        internal int FriendsRecoveryAttempts { get; set; }

        internal void Reset()
        {
            _state.Cancel();
            NextStepAt = NoScheduledRecovery;
            _roomState.BoundRoomId = null;
            FriendsRecoveryAttempts = NoRecoveryAttempts;
            FriendsSubscriptionUntil = null;
            _chatConnection.ResetRecovery();
        }

        internal bool Advance(long now)
        {
            bool hasAdvanced = false;

            CloseExpiredSubscriptionChannels(now);

            if (_state.Until.HasValue && now >= _state.Until.Value)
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

            long? invitationDeadline = _getInvitationDeadline();
            if (invitationDeadline.HasValue && now >= invitationDeadline.Value)
            {
                _closeFriends();
            }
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
            if (FriendsSubscriptionUntil.HasValue && now >= FriendsSubscriptionUntil.Value)
            {
                _closeFriends();
            }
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
                _matchRecovery.Discover();
                _state.MarkExhaustedIfPending();
                hasAdvanced = true;
            }

            return hasAdvanced;
        }

        private bool IsReadyToFinalizeExpiredRecovery()
        {
            bool isIdleWithContext = _state.Context != null
                && !_state.LobbyUntil.HasValue
                && !_matchState.SubscriptionUntil.HasValue
                && !_roomState.EnteringRoomId.HasValue;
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

            if (_state.IsPending)
            {
                hasAdvanced = _matchRecovery.Advance();
            }
            else if (!_friendsChannel.IsAvailable && FriendsRecoveryAttempts < SecondaryRecoveryAttemptLimit)
            {
                FriendsRecoveryAttempts++;
                _openFriends();
                hasAdvanced = true;
            }
            else if (_session.HasRegisteredSession && _roomState.CurrentRoom != null
                && !_chatChannel.IsAvailable && _chatConnection.RecoveryAttempts < SecondaryRecoveryAttemptLimit)
            {
                _chatConnection.RecoveryAttempts++;
                _chatConnection.Open(ReplyMilliseconds);
                hasAdvanced = true;
            }

            return hasAdvanced;
        }
    }
}