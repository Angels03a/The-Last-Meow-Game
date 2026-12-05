using System;
using System.Diagnostics;
using System.ServiceModel;

using log4net;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsSubscription
    {
        private const int RecoveryAttemptLimit = 3;
        private const int NoRecoveryAttempts = 0;
        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendsSubscription));
        private readonly FriendsChannel _channel;
        private readonly FriendsState _friendsState;
        private readonly RoomInvitationConnection _invitations;
        private readonly Stopwatch _clock;
        private readonly Func<FriendsCallback> _createCallback;
        private readonly SessionState _session;
        private readonly Action _reportLinkFailure;
        private int _recoveryAttempts;

        internal FriendsSubscription(FriendsChannel channel, FriendsState friendsState,
            RoomInvitationConnection invitations, Stopwatch clock, Func<FriendsCallback> createCallback,
            SessionState session, Action reportLinkFailure)
        {
            _channel = channel;
            _friendsState = friendsState;
            _invitations = invitations;
            _clock = clock;
            _createCallback = createCallback;
            _session = session;
            _reportLinkFailure = reportLinkFailure;
        }

        private long? SubscriptionUntil { get; set; }

        internal bool TryRecover()
        {
            bool hasAttempted = !_channel.IsAvailable && _recoveryAttempts < RecoveryAttemptLimit;

            if (hasAttempted)
            {
                _recoveryAttempts++;
                Open();
            }

            return hasAttempted;
        }

        internal void RequestRecovery()
        {
            _recoveryAttempts = NoRecoveryAttempts;
        }

        internal void ResetRecovery()
        {
            SubscriptionUntil = null;
            _recoveryAttempts = NoRecoveryAttempts;
        }

        internal void ClearPending()
        {
            SubscriptionUntil = null;
        }

        internal void CloseIfExpired(long now)
        {
            if (SubscriptionUntil.HasValue && now >= SubscriptionUntil.Value)
            {
                Close();
            }
        }

        private void Open()
        {
            bool wasFriendsChannelOpened = false;

            try
            {
                _channel.Open(_createCallback());
                SubscriptionUntil = _clock.ElapsedMilliseconds
                    + RecoveryCoordinator.ReplyMilliseconds;
                ConnectionTimeouts.Send(_channel.Channel, SendSubscription);
                wasFriendsChannelOpened = true;
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al abrir el canal de amigos.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al abrir el canal de amigos.", timeoutException);
            }

            if (!wasFriendsChannelOpened)
            {
                Close();
                _reportLinkFailure();
            }
        }

        internal void Close()
        {
            bool wasAcceptancePending = _invitations.ClearAcceptance();
            SubscriptionUntil = null;
            _friendsState.ClearFriends();
            _channel.Abort();

            _invitations.NotifyChannelClosed(wasAcceptancePending);
        }

        internal void SendSubscription()
        {
            _channel.Client.SubscribeToFriends(_session.SessionToken);
        }
    }
}