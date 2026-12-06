using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        public MatchDelivery TryCatchFugitiveKitten(SessionChannelCaller caller)
        {
            return RunFugitiveKittenOperation(caller, CatchKittenInLock);
        }

        public MatchDelivery CheckFugitiveKittenDeadline(SessionChannelCaller caller)
        {
            return RunFugitiveKittenOperation(caller, CheckKittenDeadlineInLock);
        }

        internal FugitiveKittenSnapshot FindFugitiveKitten(Guid matchId, int userId)
        {
            FugitiveKittenSnapshot snapshot = null;
            lock (_sessionsLock)
            {
                MatchRecord match;
                if (_matchesById.TryGetValue(matchId, out match) && match.ParticipantUserIds.Contains(userId)
                    && match.Kitten != null)
                {
                    FugitiveKittenState kitten = match.Kitten;
                    snapshot = new FugitiveKittenSnapshot
                    {
                        StartedAtUtc = kitten.StartedAtUtc,
                        PausedAtUtc = kitten.PausedAtUtc,
                        ExpiresAtUtc = kitten.ExpiresAtUtc,
                        Route = kitten.Route,
                        Color = kitten.Color,
                        KittenStatus = kitten.Outcome,
                        WinnerUserId = kitten.WinnerUserId,
                        Version = match.Version
                    };
                }
            }
            return snapshot;
        }

        private MatchDelivery RunFugitiveKittenOperation(SessionChannelCaller caller,
            Func<MatchRecord, int, DateTime, MatchDelivery> operation)
        {
            MatchDelivery delivery;
            lock (_sessionsLock)
            {
                OperationResult result = ValidateMatchActionInLock(
                    caller,
                    out PlayerSession session,
                    out MatchRecord match);
                if (result.IsSuccess)
                {
                    DateTime nowUtc = _readUtcNow();
                    delivery = MatchDelivery.CreateRejected(ErrorKeys.Common.Unexpected);
                    if (PlayerExit.IsUtc(nowUtc))
                    {
                        delivery = operation(match, session.UserId, nowUtc);
                    }
                }
                else
                {
                    delivery = MatchDelivery.CreateRejected(result.ErrorKey);
                }
            }

            PersistPendingMatchFinalizations();
            return delivery;
        }

        private MatchDelivery CatchKittenInLock(MatchRecord match, int userId, DateTime nowUtc)
        {
            bool hasStateChanged = ExpireMatchDeadlinesInLock(match, nowUtc);
            FugitiveKittenState kitten = match.Kitten;
            bool isAvailable = kitten != null && IsActiveKitten(kitten);
            bool wasRejected = false;
            if (isAvailable && match.MatchState.Phase != RoundPhase.MatchFinished
                && kitten.Route.CanCatchAt(nowUtc - kitten.StartedAtUtc))
            {
                wasRejected = match.MatchState.GrantExtraLife(userId) != ExtraLifeStatus.Granted;
                if (!wasRejected)
                {
                    kitten.MarkCaught(userId);
                    hasStateChanged = true;
                }
            }

            IReadOnlyList<MatchViewDelivery> views = PublishKittenChangesInLock(match, hasStateChanged);
            MatchDelivery delivery;
            if (wasRejected)
            {
                delivery = MatchDelivery.CreateRejected(ErrorKeys.Common.Unexpected, views);
            }
            else
            {
                delivery = MatchDelivery.CreateAccepted(views);
            }

            return delivery;
        }

        private MatchDelivery CheckKittenDeadlineInLock(MatchRecord match, int userId, DateTime nowUtc)
        {
            bool hasStateChanged = ExpireMatchDeadlinesInLock(match, nowUtc);
            IReadOnlyList<MatchViewDelivery> views = PublishKittenChangesInLock(match, hasStateChanged);
            bool hasUnchangedKitten = !hasStateChanged && match.Kitten != null;

            if (hasUnchangedKitten && match.Kitten.IsResolved)
            {
                MatchChannel channel = _matchChannelsByUserId[userId];
                MatchViewDelivery ownView = CreateViewDeliveryInLock(match, userId, channel.Callback);
                views = new List<MatchViewDelivery> { ownView }.AsReadOnly();
            }

            return MatchDelivery.CreateAccepted(views);
        }

        private IReadOnlyList<MatchViewDelivery> PublishKittenChangesInLock(MatchRecord match, bool hasStateChanged)
        {
            IReadOnlyList<MatchViewDelivery> views = _noMatchViewDeliveries;
            if (hasStateChanged)
            {
                match.Version++;
                views = CreateViewDeliveriesInLock(match);
            }

            return views;
        }

        private static FugitiveKittenPhase ResolveKittenResult(FugitiveKittenStatus outcome)
        {
            FugitiveKittenPhase result = FugitiveKittenPhase.Escaped;
            if (outcome == FugitiveKittenStatus.InProgress)
            {
                result = FugitiveKittenPhase.InProgress;
            }
            else if (outcome == FugitiveKittenStatus.Caught)
            {
                result = FugitiveKittenPhase.Caught;
            }

            return result;
        }

        private static FugitiveKittenView CreateFugitiveKittenViewInLock(MatchRecord match, DateTime nowUtc)
        {
            FugitiveKittenView view = null;
            FugitiveKittenState kitten = match.Kitten;
            if (kitten != null)
            {
                string nickname = null;
                if (kitten.WinnerUserId.HasValue)
                {
                    match.ParticipantNicknames.TryGetValue(kitten.WinnerUserId.Value, out nickname);
                }
                view = new FugitiveKittenView
                {
                    ServerTimeUtc = nowUtc,
                    StartedAtUtc = kitten.StartedAtUtc,
                    PausedAtUtc = kitten.PausedAtUtc,
                    ExpiresAtUtc = kitten.ExpiresAtUtc,
                    Color = kitten.Color,
                    KittenPhase = ResolveKittenResult(kitten.Outcome),
                    WinnerUserId = kitten.WinnerUserId,
                    WinnerNickname = nickname,
                    Segments = kitten.Route.Segments.Select(segment => new KittenSegmentView
                    {
                        Kind = segment.Kind,
                        Origin = segment.Origin,
                        Destination = segment.Destination,
                        StartMilliseconds = segment.StartMilliseconds,
                        EndMilliseconds = segment.EndMilliseconds,
                        IsCatchable = segment.IsCatchable
                    }).ToList()
                };
            }
            return view;
        }

        private sealed class FugitiveKittenState
        {
            internal FugitiveKittenState(DateTime startedAtUtc)
            {
                StartedAtUtc = startedAtUtc;
                PausedAtUtc = startedAtUtc;
                ExpiresAtUtc = startedAtUtc.AddMilliseconds(FugitiveKittenRoute.WindowMilliseconds);
                Route = new FugitiveKittenRoute();
                Color = "Orange";
            }

            internal DateTime StartedAtUtc { get; private set; }
            internal DateTime ExpiresAtUtc { get; private set; }
            internal DateTime? PausedAtUtc { get; private set; }
            internal FugitiveKittenRoute Route { get; }
            internal string Color { get; }
            internal FugitiveKittenStatus Outcome { get; private set; }
            internal int? WinnerUserId { get; private set; }
            internal bool IsResolved => Outcome != FugitiveKittenStatus.InProgress;

            internal bool SetPaused(bool isPaused, DateTime nowUtc)
            {
                bool hasPauseChanged = !IsResolved && isPaused != PausedAtUtc.HasValue;

                if (hasPauseChanged)
                {
                    if (isPaused)
                    {
                        PausedAtUtc = nowUtc;
                    }
                    else
                    {
                        TimeSpan pausedDuration = nowUtc - PausedAtUtc.Value;
                        StartedAtUtc += pausedDuration;
                        ExpiresAtUtc += pausedDuration;
                        PausedAtUtc = null;
                    }
                }

                return hasPauseChanged;
            }

            internal bool Expire(DateTime nowUtc)
            {
                bool isRunning = !IsResolved && !PausedAtUtc.HasValue;
                bool hasExpired = isRunning && nowUtc >= ExpiresAtUtc;
                if (hasExpired)
                {
                    Outcome = FugitiveKittenStatus.Escaped;
                }
                return hasExpired;
            }

            internal void MarkCaught(int userId)
            {
                WinnerUserId = userId;
                Outcome = FugitiveKittenStatus.Caught;
            }
        }

        private static bool IsActiveKitten(FugitiveKittenState kitten)
        {
            return !kitten.IsResolved && !kitten.PausedAtUtc.HasValue;
        }
    }
}
