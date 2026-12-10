using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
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
        private DateTime? _lastHeartbeatSweepUtc;


        public IReadOnlyList<Action> ProcessHeartbeat(SessionChannelCaller caller, HeartbeatPulse pulse,
            Action<int, OperationResult> echo)
        {
            List<Action> notifications = new List<Action>();

            if (pulse != null && echo != null)
            {
                bool wasEvaluated = false;

                lock (_sessionsLock)
                {
                    if (!IsKnownCallerInLock(caller))
                    {
                        notifications.Add(NotifyInvalidSession);
                    }
                    else
                    {
                        DateTime nowUtc = _readUtcNow();
                        EvaluateHeartbeatDeadlinesInLock(nowUtc, notifications);
                        wasEvaluated = true;

                        HeartbeatPulseStatus pulseStatus = EvaluateHeartbeatPulseInLock(caller, pulse, nowUtc);

                        if (pulseStatus == HeartbeatPulseStatus.InvalidSession)
                        {
                            notifications.Add(NotifyInvalidSession);
                        }
                        else if (pulseStatus == HeartbeatPulseStatus.Accepted)
                        {
                            notifications.Add(NotifyAcceptedPulse);
                        }
                    }
                }

                if (wasEvaluated)
                {
                    PersistPendingMatchFinalizations();
                    PersistPendingKickVotings();
                }
            }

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

        private bool IsKnownCallerInLock(SessionChannelCaller caller)
        {
            return caller != null && caller.HasSessionAndChannel
                && _sessionsByToken.ContainsKey(caller.SessionToken);
        }

        private HeartbeatPulseStatus EvaluateHeartbeatPulseInLock(
            SessionChannelCaller caller, HeartbeatPulse pulse, DateTime nowUtc)
        {
            HeartbeatPulseStatus pulseStatus = HeartbeatPulseStatus.Ignored;

            if (!_sessionsByToken.TryGetValue(caller.SessionToken, out PlayerSession session))
            {
                pulseStatus = HeartbeatPulseStatus.InvalidSession;
            }
            else if (PlayerExit.IsUtc(nowUtc)
                && session.Links.TryGetValue(pulse.Channel, out LinkHealth link))
            {
                bool isOwnLink = link.ChannelId == caller.ChannelId
                    && IsCurrentLinkInLock(session.UserId, pulse.Channel, caller.ChannelId);

                bool hasValidPulse = isOwnLink
                    && HasValidHeartbeatSequence(link, pulse.Sequence, pulse.ConfirmedSequence)
                    && HasValidHeartbeatTime(link, nowUtc);

                if (hasValidPulse)
                {
                    if (pulse.ConfirmedSequence != NoConfirmedSequence)
                    {
                        link.EvidenceUtc = nowUtc;
                    }

                    session.LastActivityUtc = nowUtc;
                    link.LastPulseUtc = nowUtc;
                    link.Sequence = pulse.Sequence;
                    pulseStatus = HeartbeatPulseStatus.Accepted;
                }
            }

            return pulseStatus;
        }

        private enum HeartbeatPulseStatus
        {
            Ignored,
            InvalidSession,
            Accepted
        }

        public IReadOnlyList<Action> EvaluateConnectionDeadlines(bool isEvaluationForced = true)
        {
            List<Action> notifications = CollectConnectionDeadlineNotifications(isEvaluationForced);
            PersistPendingMatchFinalizations();
            PersistPendingKickVotings();
            return notifications.AsReadOnly();
        }

        private List<Action> CollectConnectionDeadlineNotifications(bool isEvaluationForced)
        {
            List<Action> notifications = new List<Action>();
            lock (_sessionsLock)
            {
                EvaluateHeartbeatDeadlinesInLock(_readUtcNow(), notifications, isEvaluationForced);
            }

            return notifications;
        }

        private static bool HasValidHeartbeatSequence(LinkHealth link, int sequence, int confirmedSequence)
        {
            bool hasValidSequence = sequence > link.Sequence && IsValidConfirmedSequence(link, confirmedSequence);

            return hasValidSequence;
        }

        private static bool HasValidHeartbeatTime(LinkHealth link, DateTime nowUtc)
        {
            bool isRecentEvidence = nowUtc - link.EvidenceUtc < _linkSilence;
            bool hasValidTime = isRecentEvidence && IsPulseIntervalElapsed(link, nowUtc);

            return hasValidTime;
        }

        private static bool IsPulseIntervalElapsed(LinkHealth link, DateTime nowUtc)
        {
            bool isElapsed = !link.LastPulseUtc.HasValue
                || nowUtc - link.LastPulseUtc.Value >= _minimumPulseInterval;

            return isElapsed;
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
            bool isSweepDue = !_lastHeartbeatSweepUtc.HasValue
                || nowUtc - _lastHeartbeatSweepUtc.Value >= _minimumPulseInterval;
            if (PlayerExit.IsUtc(nowUtc) && (isEvaluationForced || isSweepDue))
            {
                _lastHeartbeatSweepUtc = nowUtc;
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
                                          where nowUtc - entry.Value.EvidenceUtc >= _linkSilence
                                          orderby entry.Value.EvidenceUtc, entry.Key
                                          select new ExpiredLink(session, entry.Key, entry.Value)).ToArray();

            foreach (ExpiredLink expiredLink in expiredLinks)
            {
                expiredLink.Session.Links.Remove(expiredLink.Channel);

                if (IsCurrentLinkInLock(expiredLink.Session.UserId, expiredLink.Channel, expiredLink.Link.ChannelId))
                {
                    ExpireLinkInLock(expiredLink, notifications, changedMatches);

                    _log.WarnFormat(
                        "Venció el canal {0} del jugador {1} (rol: {2}). " +
                        "No se recibió evidencia de comunicación durante al menos {3} segundos.",
                        expiredLink.Channel,
                        expiredLink.Session.UserId,
                        expiredLink.Session.Role,
                        LinkSilenceSeconds);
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

                if (!changedMatches.Contains(match))
                {
                    QueueMatchFinalizationInLock(match);
                }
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
                                where IsCurrentLinkInLock(
                                    session.UserId,
                                    entry.Key,
                                    entry.Value.ChannelId)
                                select entry).Any();

                bool hasExceededSilence = !hasLink
                    && nowUtc - session.LastActivityUtc >= _sessionSilence;

                if (hasExceededSilence
                    && !HasActiveParticipationInLock(session.UserId))
                {
                    SessionEnd sessionEnd = EndSessionInLock(
                        session, RoomExitCause.SessionEnded);

                    LogSessionCommunicationTimeout(session);

                    notifications.AddRange(
                        SessionNotificationHelper.CreateSessionEndNotifications(
                            sessionEnd));
                }
            }
        }

        private static void LogSessionCommunicationTimeout(PlayerSession session)
        {
            _log.WarnFormat(
                "Se finalizó la sesión del jugador {0} (rol: {1}) " +
                "por inactividad de al menos {2} segundos, sin canales vigentes " +
                "ni participación activa en una partida.",
                session.UserId,
                session.Role,
                SessionSilenceSeconds);
        }

        private void ExpireLinkInLock(ExpiredLink expiredLink, List<Action> notifications,
            HashSet<MatchRecord> changedMatches)
        {
            PlayerSession session = expiredLink.Session;
            int userId = session.UserId;

            if (expiredLink.Channel == HeartbeatChannel.Match)
            {
                ExpireMatchLinkInLock(expiredLink, changedMatches);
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

        private void ExpireMatchLinkInLock(ExpiredLink expiredLink, HashSet<MatchRecord> changedMatches)
        {
            int userId = expiredLink.Session.UserId;
            MatchChannel matchLink = _matchChannelsByUserId[userId];
            DateTime detectedUtc = expiredLink.Link.EvidenceUtc + _linkSilence;
            bool hasMatch = _matchesById.TryGetValue(matchLink.MatchId, out MatchRecord match);
            bool hasExpiredDeadlines = hasMatch && ExpireMatchDeadlinesInLock(match, detectedUtc);
            RemoveMatchChannelOfUserInLock(userId);

            if (hasMatch)
            {
                bool wasGraceOpened = OpenMatchGraceInLock(match, userId, detectedUtc);
                bool hasLinkLoss = wasGraceOpened || IsAwaitingReturnInLock(match, userId);

                if (hasExpiredDeadlines || hasLinkLoss)
                {
                    changedMatches.Add(match);
                }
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

        private static bool IsValidConfirmedSequence(LinkHealth link, int confirmedSequence)
        {
            return confirmedSequence >= NoConfirmedSequence && IsNoneOrCurrentConfirmation(link, confirmedSequence);
        }

        private static bool IsNoneOrCurrentConfirmation(LinkHealth link, int confirmedSequence)
        {
            return confirmedSequence == NoConfirmedSequence || confirmedSequence == link.Sequence;
        }

        private void TrackLinkInLock(PlayerSession session, HeartbeatChannel channel, string channelId)
        {
            DateTime nowUtc = _readUtcNow();
            session.LastActivityUtc = nowUtc;
            LinkHealth link;

            if (!session.Links.TryGetValue(channel, out link) || link.ChannelId != channelId)
            {
                session.Links[channel] = new LinkHealth(channelId, nowUtc);

                _log.InfoFormat(
                    "Se estableció el canal {0} del jugador {1} (rol: {2}).",
                    channel,
                    session.UserId,
                    session.Role);
            }
        }
    }
}