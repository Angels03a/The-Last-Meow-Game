using System;

namespace TLMG.Client.Communication
{
    internal sealed class ServerRecoveryState
    {
        internal const int WindowMilliseconds = 15000;
        internal const int WindowCount = 3;
        internal const int BudgetMilliseconds = WindowMilliseconds * WindowCount;
        internal const int FirstWindow = 1;
        internal const int ProbeSpacingMilliseconds = 1000;
        internal const int ProbeExpirationMilliseconds = RecoveryCoordinator.ReplyMilliseconds;
        private const int NoWindow = 0;
        private const int NoRemainingSeconds = 0;
        private const long NoInstant = 0;
        private const double MillisecondsPerSecond = 1000;

        private readonly object _eventSender;
        private int _probeGeneration;
        private long _nextProbeAt;
        private long _probeExpiresAt;
        private int _displayedSeconds;

        internal ServerRecoveryState(object eventSender)
        {
            _eventSender = eventSender;
        }

        internal event EventHandler Changed;

        internal ServerRecoveryPhase Phase { get; private set; }
        internal long StartedAt { get; private set; }
        internal int Window { get; private set; }
        internal long WindowEndsAt { get; private set; }
        internal long DeadlineAt { get; private set; }
        internal bool IsProbeInFlight { get; private set; }
        internal bool HasLostMatchContext { get; private set; }
        internal bool HasServerFault { get; private set; }

        internal bool IsHoldingCommunication
        {
            get
            {
                return Phase == ServerRecoveryPhase.Verifying || IsRecoveringOrAwaitingDecision();
            }
        }

        internal bool IsIncidentOpen
        {
            get
            {
                return IsRecoveringOrAwaitingDecision() || Phase == ServerRecoveryPhase.Restoring;
            }
        }

        internal bool IsActive
        {
            get { return Phase == ServerRecoveryPhase.Verifying || IsIncidentOpen; }
        }

        internal bool TryStartVerification(long now)
        {
            bool wasStarted = !IsActive;

            if (wasStarted)
            {
                StartedAt = now;
                Window = FirstWindow;
                WindowEndsAt = now + WindowMilliseconds;
                DeadlineAt = now + BudgetMilliseconds;
                HasLostMatchContext = false;
                HasServerFault = false;
                IsProbeInFlight = false;
                _nextProbeAt = now;
                ChangePhase(ServerRecoveryPhase.Verifying);
            }

            return wasStarted;
        }

        internal bool TryBeginProbe(long now, out int probeGeneration)
        {
            bool isProbingPhase = Phase == ServerRecoveryPhase.Verifying || Phase == ServerRecoveryPhase.Recovering;
            bool isProbeDue = !IsProbeInFlight && IsWithinProbeSchedule(now);
            bool canProbe = isProbingPhase && isProbeDue;

            if (canProbe)
            {
                _probeGeneration++;
                IsProbeInFlight = true;
                _probeExpiresAt = now + ProbeExpirationMilliseconds;
            }

            probeGeneration = _probeGeneration;

            return canProbe;
        }

        internal bool IsCurrentProbe(int probeGeneration, long now)
        {
            bool isSameProbe = IsProbeInFlight && probeGeneration == _probeGeneration;
            bool isWithinDeadlines = now < _probeExpiresAt && now < DeadlineAt;
            bool isCurrentProbe = isSameProbe && isWithinDeadlines && IsHoldingCommunication;

            return isCurrentProbe;
        }

        internal bool TryAcceptProbeResult(int probeGeneration, long now)
        {
            bool isSameProbe = IsProbeInFlight && probeGeneration == _probeGeneration;
            bool isWithinProbeDeadline = now < _probeExpiresAt;

            if (isSameProbe)
            {
                IsProbeInFlight = false;
                _nextProbeAt = now + ProbeSpacingMilliseconds;
            }

            if (isSameProbe && !isWithinProbeDeadline)
            {
                MarkUnreachable();
            }

            bool isInsideProbeWindow = isSameProbe && isWithinProbeDeadline;
            bool isAccepted = isInsideProbeWindow && IsHoldingCommunication && now < DeadlineAt;

            return isAccepted;
        }

        internal void MarkReachable(bool isContextRestorePending)
        {
            if (Phase == ServerRecoveryPhase.Verifying)
            {
                ChangePhase(ServerRecoveryPhase.Idle);
            }
            else if (IsHoldingCommunication && isContextRestorePending)
            {
                ClearProbeAndFault();
                ChangePhase(ServerRecoveryPhase.Restoring);
            }
            else if (IsHoldingCommunication)
            {
                ClearProbeAndFault();
                ChangePhase(ServerRecoveryPhase.Recovered);
            }
        }

        internal bool TryCompleteRestoration()
        {
            bool canComplete = Phase == ServerRecoveryPhase.Restoring;

            if (canComplete)
            {
                ChangePhase(ServerRecoveryPhase.Recovered);
            }

            return canComplete;
        }

        internal bool TryReturnToRecovering(long now)
        {
            bool canReturn = Phase == ServerRecoveryPhase.Restoring && now < DeadlineAt;

            if (canReturn)
            {
                ResumeProbing(now);
            }

            return canReturn;
        }

        internal void MarkUnreachable()
        {
            UpdateServerFault(false);
            MoveVerificationToRecovering();
        }

        internal void MarkServerFault()
        {
            UpdateServerFault(true);
            MoveVerificationToRecovering();
        }

        internal void MarkSessionRejected()
        {
            if (IsActive)
            {
                IsProbeInFlight = false;
                ChangePhase(ServerRecoveryPhase.SessionRejected);
            }
        }

        internal void MarkMatchContextLost()
        {
            HasLostMatchContext = true;
        }

        internal bool HasFirstWindowElapsed(long now)
        {
            bool hasElapsed = IsRecoveringOrRestoring() && Window == FirstWindow && IsBetweenWindowAndDeadline(now);

            return hasElapsed;
        }

        internal bool Evaluate(long now)
        {
            ServerRecoveryPhase previousPhase = Phase;
            ExpireOverdueProbe(now);

            if (IsActive && now >= DeadlineAt)
            {
                IsProbeInFlight = false;
                ChangePhase(ServerRecoveryPhase.Exhausted);
            }
            else if (IsActive && IsDecisionWindowDue(now))
            {
                ChangePhase(ServerRecoveryPhase.AwaitingDecision);
            }

            bool hasPhaseChanged = Phase != previousPhase;

            return hasPhaseChanged;
        }

        internal bool TryContinue(long now)
        {
            bool canContinue = Phase == ServerRecoveryPhase.AwaitingDecision && now < DeadlineAt;

            if (canContinue)
            {
                Window++;
                WindowEndsAt = StartedAt + (long)Window * WindowMilliseconds;
                ResumeProbing(now);
            }

            return canContinue;
        }

        internal bool TryCancel()
        {
            bool canCancel = IsIncidentOpen;

            if (canCancel)
            {
                IsProbeInFlight = false;
                ChangePhase(ServerRecoveryPhase.Cancelled);
            }

            return canCancel;
        }

        internal int GetRemainingSeconds(long now)
        {
            long remainingUntil = WindowEndsAt;
            int remainingSeconds = NoRemainingSeconds;

            if (Phase == ServerRecoveryPhase.AwaitingDecision)
            {
                remainingUntil = DeadlineAt;
            }

            if (IsIncidentOpen && now < remainingUntil)
            {
                remainingSeconds = (int)Math.Ceiling((remainingUntil - now) / MillisecondsPerSecond);
            }

            return remainingSeconds;
        }

        internal bool TryRefreshCountdown(long now)
        {
            int remainingSeconds = GetRemainingSeconds(now);
            bool hasChanged = IsIncidentOpen && remainingSeconds != _displayedSeconds;

            if (hasChanged)
            {
                _displayedSeconds = remainingSeconds;
                Changed?.Invoke(_eventSender, EventArgs.Empty);
            }

            return hasChanged;
        }

        internal void Reset()
        {
            bool wasIdle = Phase == ServerRecoveryPhase.Idle;
            StartedAt = NoInstant;
            Window = NoWindow;
            WindowEndsAt = NoInstant;
            DeadlineAt = NoInstant;
            IsProbeInFlight = false;
            HasLostMatchContext = false;
            HasServerFault = false;
            _nextProbeAt = NoInstant;
            _probeExpiresAt = NoInstant;
            _displayedSeconds = NoRemainingSeconds;

            if (!wasIdle)
            {
                ChangePhase(ServerRecoveryPhase.Idle);
            }
        }

        private void ResumeProbing(long now)
        {
            _nextProbeAt = now;
            if (now < WindowEndsAt)
            {
                ChangePhase(ServerRecoveryPhase.Recovering);
            }
            else
            {
                ChangePhase(ServerRecoveryPhase.AwaitingDecision);
            }
        }

        private void MoveVerificationToRecovering()
        {
            if (Phase == ServerRecoveryPhase.Verifying)
            {
                ChangePhase(ServerRecoveryPhase.Recovering);
            }
        }

        private void UpdateServerFault(bool hasServerFault)
        {
            if (HasServerFault != hasServerFault)
            {
                HasServerFault = hasServerFault;
                Changed?.Invoke(_eventSender, EventArgs.Empty);
            }
        }

        private void ClearProbeAndFault()
        {
            IsProbeInFlight = false;
            HasServerFault = false;
        }

        private void ExpireOverdueProbe(long now)
        {
            if (IsProbeInFlight && now >= _probeExpiresAt)
            {
                IsProbeInFlight = false;
                _nextProbeAt = now + ProbeSpacingMilliseconds;
                MarkUnreachable();
            }
        }

        private void ChangePhase(ServerRecoveryPhase phase)
        {
            Phase = phase;
            Changed?.Invoke(_eventSender, EventArgs.Empty);
        }

        private bool IsDecisionWindowDue(long now)
        {
            return Phase != ServerRecoveryPhase.AwaitingDecision && now >= WindowEndsAt;
        }

        private bool IsRecoveringOrRestoring()
        {
            return Phase == ServerRecoveryPhase.Recovering || Phase == ServerRecoveryPhase.Restoring;
        }

        private bool IsBetweenWindowAndDeadline(long now)
        {
            return now >= WindowEndsAt && now < DeadlineAt;
        }

        private bool IsRecoveringOrAwaitingDecision()
        {
            return Phase == ServerRecoveryPhase.Recovering || Phase == ServerRecoveryPhase.AwaitingDecision;
        }

        private bool IsWithinProbeSchedule(long now)
        {
            return now >= _nextProbeAt && now < WindowEndsAt;
        }
    }
}
