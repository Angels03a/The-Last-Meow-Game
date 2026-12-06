using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Engine;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private const int CollectiveRecoverySeconds = 15;
        private const int MinimumCollectivePlayerCount = 2;
        private const int MinimumRecoveredPlayersToContinue = 2;
        private const int LeavingPlayerCount = 1;
        private const int SingleSurvivorCount = 1;

        private static readonly TimeSpan _collectiveRecovery = TimeSpan.FromSeconds(CollectiveRecoverySeconds);

        private readonly Dictionary<Guid, string> _pendingCancellationDiagnostics =
            new Dictionary<Guid, string>();

        private bool EvaluateCollectiveLossInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;

            bool isUtc = PlayerExit.IsUtc(nowUtc);
            if (isUtc && !match.CollectiveLossDeadlineUtc.HasValue
                && TryFindCollectiveLossStart(match, nowUtc, out DateTime startedAtUtc))
            {
                hasChanged = OpenCollectiveLossInLock(match, startedAtUtc);
            }

            if (isUtc && match.CollectiveLossDeadlineUtc.HasValue && IsCollectiveLossDue(match, nowUtc))
            {
                hasChanged |= ResolveCollectiveLossInLock(match, nowUtc);
            }

            return hasChanged;
        }

        private static bool IsCollectiveLossDue(MatchRecord match, DateTime nowUtc)
        {
            return nowUtc >= match.CollectiveLossDeadlineUtc.Value
                || match.MatchState.Phase == RoundPhase.MatchFinished;
        }

        private static bool TryFindCollectiveLossStart(MatchRecord match, DateTime nowUtc, out DateTime startedAtUtc)
        {
            MatchPlayer[] activePlayers = match.MatchState.Players.Where(player => player.IsInPlay).ToArray();
            bool isCandidate = IsUnfinishedWithEstablishedLinks(match)
                && activePlayers.Length >= MinimumCollectivePlayerCount
                && activePlayers.All(player => HasLostEstablishedLink(match, player.PlayerId));
            bool isCollectiveLoss = false;
            startedAtUtc = nowUtc;

            if (isCandidate)
            {
                PlayerExit[] losses = activePlayers.Select(player => match.Disconnections[player.PlayerId]).ToArray();
                startedAtUtc = losses.Max(loss => loss.StartedAtUtc);
                isCollectiveLoss = IsStartBeforeEveryLoss(startedAtUtc, nowUtc, losses)
                    && startedAtUtc <= DateTime.MaxValue - _collectiveRecovery;
            }

            return isCollectiveLoss;
        }

        private static bool HasLostEstablishedLink(MatchRecord match, int userId)
        {
            bool hasLostEstablishedLink = match.LinkedUserIds.Contains(userId)
                && match.Disconnections.ContainsKey(userId);

            return hasLostEstablishedLink;
        }

        private bool OpenCollectiveLossInLock(MatchRecord match, DateTime startedAtUtc)
        {
            bool hasChanged = ExpireGameDeadlinesInLock(match, startedAtUtc);

            if (match.MatchState.Phase != RoundPhase.MatchFinished)
            {
                match.HasReportedCancellationRejection = false;
                match.CollectiveLossDeadlineUtc = startedAtUtc + _collectiveRecovery;
                hasChanged = true;
            }

            return hasChanged;
        }

        private bool ResolveCollectiveLossInLock(MatchRecord match, DateTime nowUtc)
        {
            int[] recoveredUserIds = FindRecoveredMembersInLock(match);
            int[] unrecoveredUserIds = FindUnrecoveredMembersInLock(match);
            bool hasChanged = true;

            if (match.MatchState.Phase == RoundPhase.MatchFinished)
            {
                match.CollectiveLossDeadlineUtc = null;
                hasChanged = false;
            }
            else if (!CanContinueAfterCollectiveLoss(recoveredUserIds.Length, unrecoveredUserIds.Length))
            {
                hasChanged = CancelPendingMembers(match, unrecoveredUserIds);
            }
            else if (TryRemoveUnrecoveredPlayersInLock(match))
            {
                hasChanged = TryReleaseCompetitiveHoldInLock(match, nowUtc);
            }
            else
            {
                hasChanged = CancelPendingMembers(match, FindUnrecoveredMembersInLock(match));
            }

            return hasChanged;
        }

        private static bool CanContinueAfterCollectiveLoss(int recoveredCount, int unrecoveredCount)
        {
            bool canContinue = unrecoveredCount == EmptyCount
                || recoveredCount >= MinimumRecoveredPlayersToContinue;

            return canContinue;
        }

        private bool TryRemoveUnrecoveredPlayersInLock(MatchRecord match)
        {
            IGrouping<DateTime, int>[] exitGroups = (from userId in FindUnrecoveredMembersInLock(match)
                                                     group userId by match.Disconnections[userId].EffectiveAtUtc
                                                     into exitGroup
                                                     orderby exitGroup.Key
                                                     select exitGroup).ToArray();
            bool canRemove = true;

            foreach (IGrouping<DateTime, int> exitGroup in exitGroups)
            {
                if (canRemove)
                {
                    canRemove = TryRemoveExitGroupInLock(match, exitGroup);
                }
            }

            return canRemove;
        }

        private bool TryRemoveExitGroupInLock(MatchRecord match, IEnumerable<int> userIds)
        {
            Dictionary<int, PlayerExit> exits = CreatePendingExits(match, userIds);
            bool wasRemoved = ApplyExpiredExitsInLock(match, exits);

            if (wasRemoved)
            {
                foreach (int userId in exits.Keys)
                {
                    match.Disconnections.Remove(userId);
                }
            }

            return wasRemoved;
        }

        private bool CompleteCollectiveRecoveryInLock(MatchRecord match, DateTime nowUtc)
        {
            bool wasCompleted = false;

            if (match.CollectiveLossDeadlineUtc.HasValue
                && FindUnrecoveredMembersInLock(match).Length == EmptyCount)
            {
                wasCompleted = TryReleaseCompetitiveHoldInLock(match, nowUtc);
            }

            return wasCompleted;
        }

        private bool TryReleaseCompetitiveHoldInLock(MatchRecord match, DateTime nowUtc)
        {
            PunishmentStatus resumeStatus = ResumeSuspendedPunishmentInLock(match, nowUtc);
            bool canRelease = IsAcceptedResume(resumeStatus);

            if (canRelease)
            {
                ClearCollectiveLoss(match);
                UpdateKittenClockInLock(match, nowUtc);
            }
            else
            {
                PlayerExitStatus status = match.MatchState.CancelAfterCollectiveRecoveryFailure();
                canRelease = CompleteCancellationInLock(match, status);
                RecordCancellationDiagnostic(match, $"Restauración: {resumeStatus}. Cancelación: {status}");
            }

            return canRelease;
        }

        private bool ResumePausedPunishmentInLock(MatchRecord match, DateTime nowUtc)
        {
            bool hasChanged = false;

            if (HasResumablePunishment(match) && HasNoOpenIncident(match))
            {
                hasChanged = TryReleaseCompetitiveHoldInLock(match, nowUtc);
            }

            return hasChanged;
        }

        private static bool HasResumablePunishment(MatchRecord match)
        {
            return HasPunishmentWithRemainingTime(match) && match.MatchState.Phase == RoundPhase.PunishmentPending;
        }

        private static bool HasPunishmentWithRemainingTime(MatchRecord match)
        {
            PendingPunishment pendingPunishment = match.MatchState.PendingPunishment;

            return pendingPunishment != null && pendingPunishment.RemainingTime.HasValue;
        }

        private static bool HasNoOpenIncident(MatchRecord match)
        {
            return match.Disconnections.Count == EmptyCount && !match.CollectiveLossDeadlineUtc.HasValue;
        }

        private PunishmentStatus ResumeSuspendedPunishmentInLock(MatchRecord match, DateTime nowUtc)
        {
            PendingPunishment pendingPunishment = match.MatchState.PendingPunishment;
            PunishmentStatus status = PunishmentStatus.NoPunishmentPending;

            if (pendingPunishment != null)
            {
                status = match.MatchState.ResumePunishment(
                    pendingPunishment.PunishedPlayerId, nowUtc, _pickRandomIndex);

                if (status == PunishmentStatus.CardRemoved)
                {
                    match.LastChallenge?.ResolvePunishment(MatchPunishmentResolution.ChosenAtRandom);
                    DiscardEndedBlindSlots(match);
                }
            }

            return status;
        }

        private bool CancelPendingMembers(MatchRecord match, IEnumerable<int> userIds)
        {
            Dictionary<int, PlayerExit> exits = CreatePendingExits(match, userIds);
            PlayerExitStatus status = match.MatchState.CancelByCollectiveDisconnection(exits);
            bool wasCancelled = CompleteCancellationInLock(match, status);
            if (!wasCancelled)
            {
                RecordCancellationDiagnostic(match, $"Cancelación: {status}");
            }

            return wasCancelled;
        }

        private void RecordCancellationDiagnostic(MatchRecord match, string diagnostic)
        {
            if (!match.HasReportedCancellationRejection)
            {
                _pendingCancellationDiagnostics[match.MatchId] = diagnostic;
                match.HasReportedCancellationRejection = true;
            }
        }

        private static bool CompleteCancellationInLock(MatchRecord match, PlayerExitStatus status)
        {
            bool wasCancelled = status == PlayerExitStatus.MatchFinished;
            if (wasCancelled)
            {
                ClearCollectiveLoss(match);
                UpdateChallengeAfterExit(match, status);
                DiscardEndedBlindSlots(match);
            }

            return wasCancelled;
        }

        private static void ClearCollectiveLoss(MatchRecord match)
        {
            match.Disconnections.Clear();
            match.CollectiveLossDeadlineUtc = null;
        }

        private PlayerExitStatus RemoveLeavingPlayerInLock(MatchRecord match, int userId, PlayerExit playerExit)
        {
            PlayerExitStatus status;

            if (IsLastExitDuringCollectiveLoss(match, userId))
            {
                Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit> { [userId] = playerExit };
                status = match.MatchState.CancelByCollectiveDisconnection(exits);
                if (status == PlayerExitStatus.MatchFinished)
                {
                    ClearCollectiveLoss(match);
                }
            }
            else
            {
                status = match.MatchState.RemovePlayer(userId, playerExit, _pickRandomIndex);
            }

            return status;
        }

        private static bool IsLastExitDuringCollectiveLoss(MatchRecord match, int userId)
        {
            MatchPlayer[] playersInPlay = match.MatchState.Players.Where(player => player.IsInPlay).ToArray();
            bool isLastExit = match.CollectiveLossDeadlineUtc.HasValue
                && playersInPlay.Any(player => player.PlayerId == userId)
                && playersInPlay.Length - LeavingPlayerCount <= SingleSurvivorCount;

            return isLastExit;
        }

        private static Dictionary<int, PlayerExit> CreatePendingExits(MatchRecord match, IEnumerable<int> userIds)
        {
            Dictionary<int, PlayerExit> exits = userIds.ToDictionary(userId => userId,
                userId => match.Disconnections[userId]);

            return exits;
        }

        private int[] FindCollectiveMembersInLock(MatchRecord match)
        {
            int[] memberUserIds = (from player in match.MatchState.Players
                                   where player.IsInPlay && match.Disconnections.ContainsKey(player.PlayerId)
                                   select player.PlayerId).ToArray();

            return memberUserIds;
        }

        private int[] FindRecoveredMembersInLock(MatchRecord match)
        {
            int[] recoveredUserIds = FindCollectiveMembersInLock(match)
                .Where(userId => IsBoundToMatchInLock(match, userId)).ToArray();

            return recoveredUserIds;
        }

        private int[] FindUnrecoveredMembersInLock(MatchRecord match)
        {
            int[] unrecoveredUserIds = FindCollectiveMembersInLock(match)
                .Where(userId => IsAwaitingReturnInLock(match, userId)).ToArray();

            return unrecoveredUserIds;
        }

        private bool IsAwaitingReturnInLock(MatchRecord match, int userId)
        {
            bool isAwaitingReturn = match.Disconnections.ContainsKey(userId) && !IsBoundToMatchInLock(match, userId);

            return isAwaitingReturn;
        }

        private bool IsBoundToMatchInLock(MatchRecord match, int userId)
        {
            bool isBound = _matchChannelsByUserId.TryGetValue(userId, out MatchChannel channel)
                && channel.MatchId == match.MatchId;

            return isBound;
        }

        private static DateTime FindReconnectDeadline(MatchRecord match, PlayerExit disconnection)
        {
            DateTime deadlineUtc = disconnection.EffectiveAtUtc;

            if (match.CollectiveLossDeadlineUtc.HasValue)
            {
                deadlineUtc = match.CollectiveLossDeadlineUtc.Value;
            }

            return deadlineUtc;
        }

        private static bool IsWithinReconnectDeadline(MatchRecord match, PlayerExit disconnection, DateTime nowUtc)
        {
            bool isWithinDeadline = nowUtc < FindReconnectDeadline(match, disconnection);

            return isWithinDeadline;
        }

        private static bool IsUnfinishedWithEstablishedLinks(MatchRecord match)
        {
            return match.MatchState.Phase != RoundPhase.MatchFinished && match.AwaitingFirstLink.Count == EmptyCount;
        }

        private static bool IsStartBeforeEveryLoss(DateTime startedAtUtc, DateTime nowUtc, PlayerExit[] losses)
        {
            return startedAtUtc <= nowUtc && startedAtUtc < losses.Min(loss => loss.EffectiveAtUtc);
        }
    }
}