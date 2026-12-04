using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Helpers;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private const int NoConfirmedSequence = 0;
        private const int LinkSilenceSeconds = 9;
        private const int SessionSilenceSeconds = 30;
        private const int MinimumPulseIntervalSeconds = 1;

        private static readonly TimeSpan _linkSilence = TimeSpan.FromSeconds(LinkSilenceSeconds);
        private static readonly TimeSpan _sessionSilence = TimeSpan.FromSeconds(SessionSilenceSeconds);
        private static readonly TimeSpan _minimumPulseInterval = TimeSpan.FromSeconds(MinimumPulseIntervalSeconds);
        private DateTime _nextHeartbeatSweepUtc;

        private void TrackLinkInLock(PlayerSession session, HeartbeatChannel channel, string channelId)
        {
            DateTime nowUtc = _readUtcNow();
            session.LastActivityUtc = nowUtc;
            LinkHealth link;

            if (!session.Links.TryGetValue(channel, out link) || link.ChannelId != channelId)
            {
                session.Links[channel] = new LinkHealth(channelId, nowUtc);
            }
        }

        public IReadOnlyList<Action> ProcessHeartbeat(SessionChannelCaller caller, HeartbeatPulse pulse,
            Action<int, OperationResult> echo)
        {
            List<Action> notifications = new List<Action>();
            lock (_sessionsLock)
            {
                DateTime nowUtc = _readUtcNow();
                EvaluateHeartbeatDeadlinesInLock(nowUtc, notifications);
                PlayerSession session;
                LinkHealth link;

                if (string.IsNullOrEmpty(caller.SessionToken)
                    || !_sessionsByToken.TryGetValue(caller.SessionToken, out session))
                {
                    notifications.Add(NotifyInvalidSession);
                }
                else if (PlayerExit.IsUtc(nowUtc) && session.Links.TryGetValue(pulse.Channel, out link))
                {
                    bool isCurrentCallerLink = link.ChannelId == caller.ChannelId
                        && IsCurrentLinkInLock(session.UserId, pulse.Channel, caller.ChannelId);

                    if (isCurrentCallerLink
                        && HasValidHeartbeatSequence(link, pulse.Sequence, pulse.ConfirmedSequence)
                        && HasValidHeartbeatTime(link, nowUtc))
                    {
                        if (pulse.ConfirmedSequence != NoConfirmedSequence)
                        {
                            link.EvidenceUtc = nowUtc;
                        }

                        session.LastActivityUtc = nowUtc;
                        link.LastPulseUtc = nowUtc;
                        link.Sequence = pulse.Sequence;
                        notifications.Add(NotifyAcceptedPulse);
                    }
                }
            }

            PersistPendingMatchFinalizations();
            PersistPendingKickVotings();
            IReadOnlyList<Action> readOnlyNotifications = notifications.AsReadOnly();

            void NotifyInvalidSession()
            {
                OperationResult heartbeatResult = new OperationResult
                {
                    IsSuccess = false,
                    ErrorKey = ErrorKeys.Common.InvalidSession
                };
                echo(pulse.Sequence, heartbeatResult);
            }

            void NotifyAcceptedPulse()
            {
                OperationResult heartbeatResult = new OperationResult
                {
                    IsSuccess = true,
                    ErrorKey = string.Empty
                };
                echo(pulse.Sequence, heartbeatResult);
            }

            return readOnlyNotifications;
        }

        public IReadOnlyList<Action> EvaluateConnectionDeadlines(bool isEvaluationForced = true)
        {
            List<Action> notifications = new List<Action>();
            lock (_sessionsLock)
            {
                EvaluateHeartbeatDeadlinesInLock(_readUtcNow(), notifications, isEvaluationForced);
            }

            PersistPendingMatchFinalizations();
            PersistPendingKickVotings();
            IReadOnlyList<Action> readOnlyNotifications = notifications.AsReadOnly();

            return readOnlyNotifications;
        }

        private static bool HasValidHeartbeatSequence(LinkHealth link, int sequence, int confirmedSequence)
        {
            bool hasValidSequence = sequence > link.Sequence && confirmedSequence >= NoConfirmedSequence
                && (confirmedSequence == NoConfirmedSequence || confirmedSequence == link.Sequence);

            return hasValidSequence;
        }

        private static bool HasValidHeartbeatTime(LinkHealth link, DateTime nowUtc)
        {
            bool hasValidTime = nowUtc < link.EvidenceUtc + _linkSilence
                && (!link.LastPulseUtc.HasValue || nowUtc - link.LastPulseUtc.Value >= _minimumPulseInterval);

            return hasValidTime;
        }

        private bool IsCurrentLinkInLock(int userId, HeartbeatChannel channel, string channelId)
        {
            Dictionary<string, int> channelOwners = _matchUserIdsByChannelId;
            if (channel == HeartbeatChannel.Friends)
            {
                channelOwners = _userIdsByFriendsChannelId;
            }
            else if (channel == HeartbeatChannel.Lobby)
            {
                channelOwners = _userIdsByChannelId;
            }
            else if (channel == HeartbeatChannel.Chat)
            {
                channelOwners = _chatUserIdsByChannelId;
            }

            int ownerUserId;
            bool isCurrentLink = channelOwners.TryGetValue(channelId, out ownerUserId) && ownerUserId == userId;

            return isCurrentLink;
        }

        private void EvaluateHeartbeatDeadlinesInLock(
            DateTime nowUtc, List<Action> notifications, bool isEvaluationForced = false)
        {
            if (PlayerExit.IsUtc(nowUtc) && (isEvaluationForced || nowUtc >= _nextHeartbeatSweepUtc))
            {
                _nextHeartbeatSweepUtc = nowUtc + _minimumPulseInterval;
                HashSet<MatchRecord> changedMatches = new HashSet<MatchRecord>();
                ExpireSilentLinksInLock(nowUtc, notifications, changedMatches);
                CollectChangedMatchNotificationsInLock(nowUtc, notifications, changedMatches);
                ExpireInactiveSessionsInLock(nowUtc, notifications);
            }
        }

        private void ExpireSilentLinksInLock(DateTime nowUtc, List<Action> notifications,
            HashSet<MatchRecord> changedMatches)
        {
            ExpiredLink[] expiredLinks = (from session in _sessionsByToken.Values
                                          from entry in session.Links
                                          where entry.Value.EvidenceUtc + _linkSilence <= nowUtc
                                          orderby entry.Value.EvidenceUtc, entry.Key
                                          select new ExpiredLink(session, entry.Key, entry.Value)).ToArray();

            foreach (ExpiredLink expiredLink in expiredLinks)
            {
                expiredLink.Session.Links.Remove(expiredLink.Channel);
                if (IsCurrentLinkInLock(expiredLink.Session.UserId, expiredLink.Channel, expiredLink.Link.ChannelId))
                {
                    ExpireLinkInLock(expiredLink, notifications, changedMatches);
                }
            }
        }

        private void CollectChangedMatchNotificationsInLock(DateTime nowUtc, List<Action> notifications,
            HashSet<MatchRecord> changedMatches)
        {
            foreach (MatchRecord match in _matchesById.Values)
            {
                if (ExpireMatchDeadlinesInLock(match, nowUtc))
                {
                    changedMatches.Add(match);
                }

                QueueMatchFinalizationInLock(match);
            }

            foreach (MatchRecord match in changedMatches)
            {
                match.Version++;
                notifications.AddRange(SessionNotificationHelper.CreateMatchViewNotifications(
                    CreateViewDeliveriesInLock(match)));
            }
        }

        private void ExpireInactiveSessionsInLock(DateTime nowUtc, List<Action> notifications)
        {
            foreach (PlayerSession session in _sessionsByToken.Values.ToArray())
            {
                bool hasLink = (from entry in session.Links
                                where IsCurrentLinkInLock(session.UserId, entry.Key, entry.Value.ChannelId)
                                select entry).Any();
                bool hasExceededSilence = !hasLink && nowUtc >= session.LastActivityUtc + _sessionSilence;

                if (hasExceededSilence
                    && !HasActiveParticipationInLock(session.UserId))
                {
                    notifications.AddRange(SessionNotificationHelper.CreateSessionEndNotifications(
                        EndSessionInLock(session, RoomExitCause.SessionEnded)));
                }
            }
        }

        private void ExpireLinkInLock(ExpiredLink expiredLink, List<Action> notifications,
            HashSet<MatchRecord> changedMatches)
        {
            PlayerSession session = expiredLink.Session;
            int userId = session.UserId;

            if (expiredLink.Channel == HeartbeatChannel.Match)
            {
                MatchChannel matchLink = _matchChannelsByUserId[userId];
                RemoveMatchChannelOfUserInLock(userId);
                MatchRecord match;
                if (_matchesById.TryGetValue(matchLink.MatchId, out match))
                {
                    DateTime detectedUtc = expiredLink.Link.EvidenceUtc + _linkSilence;
                    bool hasExpiredDeadlines = ExpireMatchDeadlinesInLock(match, detectedUtc);
                    bool wasGraceOpened = OpenMatchGraceInLock(match, userId, detectedUtc);
                    if (hasExpiredDeadlines || wasGraceOpened)
                    {
                        changedMatches.Add(match);
                    }
                }
            }
            else if (expiredLink.Channel == HeartbeatChannel.Friends)
            {
                Friend disconnectedFriend = new Friend
                {
                    UserId = userId,
                    Nickname = session.Nickname,
                    AvatarKey = AvatarCatalog.NormalizeKey(session.AvatarKey),
                    IsOnline = false
                };
                notifications.AddRange(SessionNotificationHelper.CreatePresenceNotifications(
                    FindPresenceRecipientsOfUser(userId), disconnectedFriend));
                RemoveFriendsChannelOfUser(userId);
            }
            else if (expiredLink.Channel == HeartbeatChannel.Chat)
            {
                RemoveChatChannelOfUserInLock(userId);
            }
            else if (expiredLink.Channel == HeartbeatChannel.Lobby && !DetachStartedLobbyChannelInLock(userId))
            {
                notifications.AddRange(SessionNotificationHelper.CreateRoomNotifications(
                    RemoveUserFromRoom(userId, RoomExitCause.LobbyChannelClosed, out _)));
            }
        }

        private sealed class ExpiredLink
        {
            internal ExpiredLink(PlayerSession session, HeartbeatChannel channel, LinkHealth link)
            {
                Session = session;
                Channel = channel;
                Link = link;
            }

            internal PlayerSession Session { get; }

            internal HeartbeatChannel Channel { get; }

            internal LinkHealth Link { get; }
        }
    }
}