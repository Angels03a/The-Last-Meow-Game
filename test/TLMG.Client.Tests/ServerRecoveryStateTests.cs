using System;
using TLMG.Client.Communication;
using Xunit;

namespace TLMG.Client.Tests
{
    public class ServerRecoveryStateTests
    {
        private const long DetectedAt = 1000L;
        private const long OneMillisecond = 1L;
        private const long FirstWindowEnd = DetectedAt + ServerRecoveryState.WindowMilliseconds;
        private const long SecondWindowEnd = DetectedAt + 2L * ServerRecoveryState.WindowMilliseconds;
        private const long Deadline = DetectedAt + ServerRecoveryState.BudgetMilliseconds;
        private const long ContinueDelay = 2000L;
        private const long ReplyDelay = 500L;
        private const long ProbeDeadline = DetectedAt + ServerRecoveryState.ProbeExpirationMilliseconds;
        private const long LaterIncidentAt = 90000L;
        private const int RemainingSecondsAtFirstWindowEnd = 30;
        private const int RemainingSecondsAtSecondWindowEnd = 15;
        private const int RemainingSecondsWhileRestoring = 13;
        private const int SecondWindowNumber = 2;
        private const int ExpectedChangeCount = 2;
        private readonly object _sender = new object();
        private int _changedCount;
        private object _lastSender;

        [Fact]
        public void Constructor_InitialState_HasNoRecovery()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            Assert.Equal(ServerRecoveryPhase.Idle, state.Phase);
            Assert.False(state.IsActive);
            Assert.False(state.IsIncidentOpen);
            Assert.False(state.IsProbeInFlight);
            Assert.False(state.HasLostMatchContext);
            Assert.False(state.HasServerFault);
            Assert.Equal(0, state.GetRemainingSeconds(DetectedAt));
        }

        [Fact]
        public void TryStartVerification_WhenIdle_MeasuresBudgetFromDetection()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.Changed += OnChanged;
            bool wasStarted = state.TryStartVerification(DetectedAt);
            Assert.True(wasStarted);
            Assert.Equal(ServerRecoveryPhase.Verifying, state.Phase);
            Assert.True(state.IsActive);
            Assert.False(state.IsIncidentOpen);
            Assert.Equal(DetectedAt, state.StartedAt);
            Assert.Equal(ServerRecoveryState.FirstWindow, state.Window);
            Assert.Equal(FirstWindowEnd, state.WindowEndsAt);
            Assert.Equal(Deadline, state.DeadlineAt);
            Assert.Equal(1, _changedCount);
            Assert.Same(_sender, _lastSender);
        }

        [Fact]
        public void TryStartVerification_WhileIncidentIsOpen_DoesNotExtendBudget()
        {
            ServerRecoveryState state = CreateRecoveringState();
            bool wasStarted = state.TryStartVerification(DetectedAt + ContinueDelay);
            Assert.False(wasStarted);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(DetectedAt, state.StartedAt);
            Assert.Equal(FirstWindowEnd, state.WindowEndsAt);
            Assert.Equal(Deadline, state.DeadlineAt);
        }

        [Fact]
        public void Evaluate_JustBeforeFirstWindowEnds_KeepsRecovering()
        {
            ServerRecoveryState state = CreateRecoveringState();
            bool hasChanged = state.Evaluate(FirstWindowEnd - OneMillisecond);
            Assert.False(hasChanged);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(1, state.GetRemainingSeconds(FirstWindowEnd - OneMillisecond));
        }

        [Fact]
        public void Evaluate_AtFirstWindowEnd_AwaitsDecisionUntilDeadline()
        {
            ServerRecoveryState state = CreateRecoveringState();
            bool hasChanged = state.Evaluate(FirstWindowEnd);
            Assert.True(hasChanged);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.True(state.IsIncidentOpen);
            Assert.Equal(RemainingSecondsAtFirstWindowEnd, state.GetRemainingSeconds(FirstWindowEnd));
        }

        [Fact]
        public void TryContinue_AfterFirstWindow_OpensSecondWindowWithoutExtendingDeadline()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool hasContinued = state.TryContinue(FirstWindowEnd + ContinueDelay);
            Assert.True(hasContinued);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(SecondWindowNumber, state.Window);
            Assert.Equal(SecondWindowEnd, state.WindowEndsAt);
            Assert.Equal(Deadline, state.DeadlineAt);
            Assert.Equal(DetectedAt, state.StartedAt);
        }

        [Fact]
        public void Evaluate_AtSecondWindowEnd_AwaitsDecisionAgain()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd + ContinueDelay);
            Assert.False(state.Evaluate(SecondWindowEnd - OneMillisecond));
            bool hasChanged = state.Evaluate(SecondWindowEnd);
            Assert.True(hasChanged);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.Equal(RemainingSecondsAtSecondWindowEnd, state.GetRemainingSeconds(SecondWindowEnd));
        }

        [Fact]
        public void TryContinue_AfterSecondWindow_OpensThirdWindowEndingAtDeadline()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd + ContinueDelay);
            state.Evaluate(SecondWindowEnd);
            bool hasContinued = state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(hasContinued);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(ServerRecoveryState.WindowCount, state.Window);
            Assert.Equal(Deadline, state.WindowEndsAt);
        }

        [Fact]
        public void Evaluate_AtDeadlineInThirdWindow_Exhausts()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd + ContinueDelay);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.False(state.Evaluate(Deadline - OneMillisecond));
            bool hasChanged = state.Evaluate(Deadline);
            Assert.True(hasChanged);
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
            Assert.False(state.IsActive);
        }

        [Fact]
        public void Evaluate_AtDeadlineWithoutUserAnswer_Exhausts()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            Assert.False(state.Evaluate(Deadline - OneMillisecond));
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            bool hasChanged = state.Evaluate(Deadline);
            Assert.True(hasChanged);
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
        }

        [Fact]
        public void TryContinue_AtDeadline_IsRejected()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool hasContinued = state.TryContinue(Deadline);
            Assert.False(hasContinued);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            state.Evaluate(Deadline);
            Assert.False(state.TryContinue(Deadline + ContinueDelay));
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
        }

        [Fact]
        public void TryContinue_LateAnswerToFirstQuestion_RequiresSecondConsent()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool hasContinued = state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(hasContinued);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.Equal(SecondWindowEnd, state.WindowEndsAt);
            Assert.False(state.TryBeginProbe(SecondWindowEnd + ContinueDelay, out _));
            Assert.True(state.TryContinue(SecondWindowEnd + ContinueDelay));
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(ServerRecoveryState.WindowCount, state.Window);
            Assert.Equal(Deadline, state.WindowEndsAt);
        }

        [Fact]
        public void TryContinue_WhileRecovering_IsRejected()
        {
            ServerRecoveryState state = CreateRecoveringState();
            bool hasContinued = state.TryContinue(DetectedAt + ContinueDelay);
            Assert.False(hasContinued);
            Assert.Equal(ServerRecoveryState.FirstWindow, state.Window);
        }

        [Fact]
        public void TryBeginProbe_RepeatedAttempts_DoNotRestartBudget()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int firstProbe));
            Assert.True(state.TryAcceptProbeResult(firstProbe, DetectedAt + ReplyDelay));
            state.MarkUnreachable();
            long nextProbeAt = DetectedAt + ReplyDelay + ServerRecoveryState.ProbeSpacingMilliseconds;
            Assert.False(state.TryBeginProbe(nextProbeAt - OneMillisecond, out _));
            Assert.True(state.TryBeginProbe(nextProbeAt, out int secondProbe));
            Assert.NotEqual(firstProbe, secondProbe);
            Assert.Equal(DetectedAt, state.StartedAt);
            Assert.Equal(Deadline, state.DeadlineAt);
        }

        [Fact]
        public void TryBeginProbe_WhileProbeIsInFlight_RejectsSimultaneousAttempt()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int firstProbe));
            bool hasStarted = state.TryBeginProbe(DetectedAt + ContinueDelay, out int secondProbe);
            Assert.False(hasStarted);
            Assert.Equal(firstProbe, secondProbe);
            Assert.True(state.IsProbeInFlight);
        }

        [Fact]
        public void TryBeginProbe_WhileAwaitingDecision_DoesNotProbe()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool hasStarted = state.TryBeginProbe(FirstWindowEnd + ContinueDelay, out _);
            Assert.False(hasStarted);
            Assert.False(state.IsProbeInFlight);
        }

        [Fact]
        public void MarkReachable_WhileVerifying_ReturnsToIdleWithoutIncident()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Idle, state.Phase);
            Assert.False(state.IsActive);
        }

        [Fact]
        public void MarkReachable_BeforeFirstWindowEnds_CompletesRecovery()
        {
            ServerRecoveryState state = CreateRecoveringState();
            Assert.False(state.Evaluate(FirstWindowEnd - OneMillisecond));
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
            Assert.False(state.IsActive);
            Assert.False(state.Evaluate(Deadline));
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
        }

        [Fact]
        public void MarkReachable_BeforeSecondWindowEnds_CompletesRecovery()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd + ContinueDelay);
            Assert.False(state.Evaluate(SecondWindowEnd - OneMillisecond));
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
        }

        [Fact]
        public void MarkReachable_BeforeDeadline_CompletesRecovery()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.False(state.Evaluate(Deadline - OneMillisecond));
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
        }

        [Fact]
        public void MarkReachable_WhileAwaitingDecision_CompletesRecovery()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
        }

        [Fact]
        public void TryCancel_DuringWindow_CancelsAndRejectsLateResult()
        {
            ServerRecoveryState state = CreateRecoveringState();
            Assert.True(state.TryBeginProbe(DetectedAt + ContinueDelay, out int probe));
            bool wasCancelled = state.TryCancel();
            Assert.True(wasCancelled);
            Assert.Equal(ServerRecoveryPhase.Cancelled, state.Phase);
            Assert.False(state.IsProbeInFlight);
            Assert.False(state.IsCurrentProbe(probe, DetectedAt + ContinueDelay));
            Assert.False(state.TryAcceptProbeResult(probe, DetectedAt + ContinueDelay));
        }

        [Fact]
        public void TryCancel_WhileAwaitingDecision_Cancels()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool wasCancelled = state.TryCancel();
            Assert.True(wasCancelled);
            Assert.Equal(ServerRecoveryPhase.Cancelled, state.Phase);
            Assert.False(state.Evaluate(Deadline));
            Assert.Equal(ServerRecoveryPhase.Cancelled, state.Phase);
        }

        [Fact]
        public void TryCancel_Repeated_HasNoDuplicateEffects()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.Changed += OnChanged;
            Assert.True(state.TryCancel());
            Assert.False(state.TryCancel());
            Assert.Equal(ServerRecoveryPhase.Cancelled, state.Phase);
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void TryCancel_WhileVerifying_IsRejected()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            bool wasCancelled = state.TryCancel();
            Assert.False(wasCancelled);
            Assert.Equal(ServerRecoveryPhase.Verifying, state.Phase);
        }

        [Fact]
        public void TryAcceptProbeResult_FromExhaustedIncident_IsRejected()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(state.TryBeginProbe(SecondWindowEnd + ContinueDelay, out int probe));
            state.Evaluate(Deadline);
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
            Assert.False(state.TryAcceptProbeResult(probe, Deadline));
        }

        [Fact]
        public void TryAcceptProbeResult_ExactlyAtDeadline_IsRejected()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(state.TryBeginProbe(Deadline - OneMillisecond, out int probe));
            bool isAccepted = state.TryAcceptProbeResult(probe, Deadline);
            Assert.False(isAccepted);
            Assert.False(state.IsProbeInFlight);
        }

        [Fact]
        public void TryAcceptProbeResult_JustBeforeDeadline_IsAccepted()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(state.TryBeginProbe(Deadline - ContinueDelay, out int probe));
            Assert.True(state.TryAcceptProbeResult(probe, Deadline - OneMillisecond));
        }

        [Fact]
        public void TryAcceptProbeResult_FromPreviousSession_IsRejected()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int previousProbe));
            state.Reset();
            state.TryStartVerification(LaterIncidentAt);
            Assert.True(state.TryBeginProbe(LaterIncidentAt, out int currentProbe));
            Assert.False(state.TryAcceptProbeResult(previousProbe, LaterIncidentAt));
            Assert.True(state.IsProbeInFlight);
            Assert.True(state.TryAcceptProbeResult(currentProbe, LaterIncidentAt));
        }

        [Fact]
        public void Evaluate_ProbeWithoutAnswer_ExpiresAndOpensIncident()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int probe));
            bool hasChanged = state.Evaluate(DetectedAt + ServerRecoveryState.ProbeExpirationMilliseconds);
            Assert.True(hasChanged);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.False(state.IsProbeInFlight);
            Assert.False(state.TryAcceptProbeResult(probe, DetectedAt + ContinueDelay));
        }

        [Fact]
        public void MarkSessionRejected_DuringIncident_EndsWithConfirmedInvalidSession()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkSessionRejected();
            Assert.Equal(ServerRecoveryPhase.SessionRejected, state.Phase);
            Assert.False(state.IsActive);
        }

        [Fact]
        public void MarkMatchContextLost_KeepsGeneralRecoveryBudget()
        {
            ServerRecoveryState state = CreateRecoveringState();
            Assert.True(state.HasFirstWindowElapsed(FirstWindowEnd));
            state.MarkMatchContextLost();
            state.Evaluate(FirstWindowEnd);
            Assert.True(state.HasLostMatchContext);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.Equal(DetectedAt, state.StartedAt);
            Assert.Equal(Deadline, state.DeadlineAt);
            Assert.False(state.HasFirstWindowElapsed(FirstWindowEnd));
        }

        [Fact]
        public void HasFirstWindowElapsed_DuringLaterWindow_ReturnsFalse()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd + ContinueDelay);
            Assert.False(state.HasFirstWindowElapsed(SecondWindowEnd));
        }

        [Fact]
        public void TryStartVerification_AfterRecoveredIncident_StartsNewBudget()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkMatchContextLost();
            state.MarkReachable(false);
            bool wasStarted = state.TryStartVerification(LaterIncidentAt);
            Assert.True(wasStarted);
            Assert.Equal(LaterIncidentAt, state.StartedAt);
            Assert.Equal(LaterIncidentAt + ServerRecoveryState.BudgetMilliseconds, state.DeadlineAt);
            Assert.False(state.HasLostMatchContext);
        }

        [Fact]
        public void Reset_WithOpenIncident_ClearsStateAndNotifies()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkMatchContextLost();
            state.Changed += OnChanged;
            state.Reset();
            state.Reset();
            Assert.Equal(ServerRecoveryPhase.Idle, state.Phase);
            Assert.False(state.HasLostMatchContext);
            Assert.False(state.IsProbeInFlight);
            Assert.Equal(0, state.GetRemainingSeconds(DetectedAt));
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void TryRefreshCountdown_WithinSameSecond_NotifiesOnce()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.Changed += OnChanged;
            Assert.True(state.TryRefreshCountdown(DetectedAt));
            Assert.False(state.TryRefreshCountdown(DetectedAt + OneMillisecond));
            Assert.True(state.TryRefreshCountdown(DetectedAt + ContinueDelay));
            Assert.Equal(ExpectedChangeCount, _changedCount);
        }

        [Fact]
        public void TryRefreshCountdown_WithoutIncident_DoesNotNotify()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.Changed += OnChanged;
            Assert.False(state.TryRefreshCountdown(DetectedAt));
            Assert.Equal(0, _changedCount);
        }

        [Fact]
        public void TryAcceptProbeResult_JustBeforeProbeDeadline_IsAccepted()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int probe));
            Assert.True(state.IsCurrentProbe(probe, ProbeDeadline - OneMillisecond));
            Assert.True(state.TryAcceptProbeResult(probe, ProbeDeadline - OneMillisecond));
            Assert.Equal(ServerRecoveryPhase.Verifying, state.Phase);
            Assert.False(state.IsProbeInFlight);
        }

        [Fact]
        public void TryAcceptProbeResult_ExactlyAtProbeDeadlineWithoutEvaluate_IsRejectedAndOpensIncident()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int probe));
            Assert.False(state.IsCurrentProbe(probe, ProbeDeadline));
            bool isAccepted = state.TryAcceptProbeResult(probe, ProbeDeadline);
            Assert.False(isAccepted);
            Assert.False(state.IsProbeInFlight);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
        }

        [Fact]
        public void TryAcceptProbeResult_AfterProbeDeadlineWithoutEvaluate_IsRejectedAndSpacesNextProbe()
        {
            long lateReplyAt = ProbeDeadline + ReplyDelay;
            long nextProbeAt = lateReplyAt + ServerRecoveryState.ProbeSpacingMilliseconds;
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int probe));
            Assert.False(state.TryAcceptProbeResult(probe, lateReplyAt));
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.False(state.TryBeginProbe(nextProbeAt - OneMillisecond, out _));
            Assert.True(state.TryBeginProbe(nextProbeAt, out _));
        }

        [Fact]
        public void Evaluate_ExpiredProbe_SpacesNextProbe()
        {
            long nextProbeAt = ProbeDeadline + ServerRecoveryState.ProbeSpacingMilliseconds;
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out _));
            state.Evaluate(ProbeDeadline);
            Assert.False(state.TryBeginProbe(nextProbeAt - OneMillisecond, out _));
            Assert.True(state.TryBeginProbe(nextProbeAt, out _));
        }

        [Fact]
        public void TryAcceptProbeResult_OlderProbe_DoesNotInvalidateCurrentProbe()
        {
            long currentProbeAt = ProbeDeadline + ServerRecoveryState.ProbeSpacingMilliseconds;
            long replyAt = currentProbeAt + ReplyDelay;
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            Assert.True(state.TryBeginProbe(DetectedAt, out int olderProbe));
            state.Evaluate(ProbeDeadline);
            Assert.True(state.TryBeginProbe(currentProbeAt, out int currentProbe));
            Assert.False(state.TryAcceptProbeResult(olderProbe, replyAt));
            Assert.True(state.IsProbeInFlight);
            Assert.True(state.IsCurrentProbe(currentProbe, replyAt));
            Assert.True(state.TryAcceptProbeResult(currentProbe, replyAt));
        }

        [Fact]
        public void IsCurrentProbe_AtGeneralDeadline_ReturnsFalse()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.TryContinue(FirstWindowEnd);
            state.Evaluate(SecondWindowEnd);
            state.TryContinue(SecondWindowEnd + ContinueDelay);
            Assert.True(state.TryBeginProbe(Deadline - ReplyDelay, out int probe));
            Assert.True(state.IsCurrentProbe(probe, Deadline - OneMillisecond));
            Assert.False(state.IsCurrentProbe(probe, Deadline));
        }

        [Fact]
        public void TryAcceptProbeResult_AfterFirstWindowBeforeTick_ReportsElapsedWindowFirst()
        {
            long replyAt = FirstWindowEnd + ReplyDelay;
            ServerRecoveryState state = CreateRecoveringState();
            Assert.True(state.TryBeginProbe(FirstWindowEnd - ReplyDelay, out int probe));
            Assert.True(state.HasFirstWindowElapsed(replyAt));
            state.MarkMatchContextLost();
            Assert.True(state.Evaluate(replyAt));
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.True(state.TryAcceptProbeResult(probe, replyAt));
            state.MarkReachable(false);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
            Assert.True(state.HasLostMatchContext);
        }

        [Fact]
        public void TryContinue_LateConsent_DoesNotExtendDeadline()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            bool hasContinued = state.TryContinue(Deadline - OneMillisecond);
            Assert.True(hasContinued);
            Assert.Equal(SecondWindowEnd, state.WindowEndsAt);
            Assert.Equal(Deadline, state.DeadlineAt);
            Assert.True(state.Evaluate(Deadline));
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
        }

        [Fact]
        public void MarkReachable_WithPendingContext_HoldsScreenWhileRestoring()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkReachable(true);
            Assert.Equal(ServerRecoveryPhase.Restoring, state.Phase);
            Assert.True(state.IsIncidentOpen);
            Assert.True(state.IsActive);
            Assert.False(state.IsHoldingCommunication);
            Assert.False(state.IsProbeInFlight);
        }

        [Fact]
        public void MarkReachable_WhileVerifyingWithPendingContext_ReturnsToIdle()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            state.MarkReachable(true);
            Assert.Equal(ServerRecoveryPhase.Idle, state.Phase);
        }

        [Fact]
        public void Evaluate_AtRestorationWindowEnd_RequiresConsent()
        {
            ServerRecoveryState state = CreateRestoringState();
            Assert.False(state.TryBeginProbe(DetectedAt + ContinueDelay, out _));
            Assert.True(state.HasFirstWindowElapsed(FirstWindowEnd));
            Assert.True(state.Evaluate(FirstWindowEnd));
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
        }

        [Fact]
        public void GetRemainingSeconds_WhileRestoring_CountsDownToWindowEnd()
        {
            ServerRecoveryState state = CreateRestoringState();
            Assert.Equal(RemainingSecondsWhileRestoring, state.GetRemainingSeconds(DetectedAt + ContinueDelay));
        }

        [Fact]
        public void Restoring_AtDeadline_Exhausts()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            Assert.True(state.TryContinue(FirstWindowEnd));
            Assert.True(state.Evaluate(SecondWindowEnd));
            Assert.True(state.TryContinue(SecondWindowEnd));
            state.MarkReachable(true);
            Assert.Equal(ServerRecoveryPhase.Restoring, state.Phase);
            Assert.False(state.Evaluate(Deadline - OneMillisecond));
            Assert.True(state.Evaluate(Deadline));
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
            Assert.False(state.TryCompleteRestoration());
        }

        [Fact]
        public void TryCompleteRestoration_WhileRestoring_PublishesRecoveredOnce()
        {
            ServerRecoveryState state = CreateRestoringState();
            state.Changed += OnChanged;
            Assert.True(state.TryCompleteRestoration());
            Assert.False(state.TryCompleteRestoration());
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void TryCompleteRestoration_WhileRecovering_IsRejected()
        {
            ServerRecoveryState state = CreateRecoveringState();
            Assert.False(state.TryCompleteRestoration());
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
        }

        [Fact]
        public void TryReturnToRecovering_BeforeFirstWindowEnd_PreservesAuthorizedDeadline()
        {
            ServerRecoveryState state = CreateRestoringState();
            Assert.True(state.TryReturnToRecovering(FirstWindowEnd - OneMillisecond));
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(FirstWindowEnd, state.WindowEndsAt);
            Assert.True(state.Evaluate(FirstWindowEnd));
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
        }

        [Fact]
        public void TryReturnToRecovering_FromRestoring_KeepsBudget()
        {
            ServerRecoveryState state = CreateRestoringState();
            bool hasReturned = state.TryReturnToRecovering(FirstWindowEnd + ContinueDelay);
            Assert.True(hasReturned);
            Assert.Equal(ServerRecoveryPhase.AwaitingDecision, state.Phase);
            Assert.Equal(ServerRecoveryState.FirstWindow, state.Window);
            Assert.Equal(FirstWindowEnd, state.WindowEndsAt);
            Assert.Equal(DetectedAt, state.StartedAt);
            Assert.Equal(Deadline, state.DeadlineAt);
            Assert.False(state.TryStartVerification(FirstWindowEnd + ContinueDelay));
            Assert.False(state.TryBeginProbe(FirstWindowEnd + ContinueDelay, out _));
        }

        [Fact]
        public void TryReturnToRecovering_AtDeadlineOrOutsideRestoring_IsRejected()
        {
            ServerRecoveryState restoringState = CreateRestoringState();
            ServerRecoveryState recoveringState = CreateRecoveringState();
            Assert.False(restoringState.TryReturnToRecovering(Deadline));
            Assert.Equal(ServerRecoveryPhase.Restoring, restoringState.Phase);
            Assert.False(recoveringState.TryReturnToRecovering(DetectedAt + ContinueDelay));
        }

        [Fact]
        public void TryCancel_WhileRestoring_Cancels()
        {
            ServerRecoveryState state = CreateRestoringState();
            Assert.True(state.TryCancel());
            Assert.Equal(ServerRecoveryPhase.Cancelled, state.Phase);
            Assert.False(state.TryCompleteRestoration());
        }

        [Fact]
        public void MarkServerFault_WhileVerifying_OpensIncidentWithServerCause()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            state.MarkServerFault();
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.True(state.HasServerFault);
        }

        [Fact]
        public void MarkUnreachable_AfterServerFault_ClearsServerCauseAndNotifies()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkServerFault();
            state.Changed += OnChanged;
            state.MarkUnreachable();
            Assert.False(state.HasServerFault);
            Assert.Equal(ServerRecoveryPhase.Recovering, state.Phase);
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void MarkReachable_AfterServerFault_ClearsServerCause()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkServerFault();
            state.MarkReachable(false);
            Assert.False(state.HasServerFault);
            Assert.Equal(ServerRecoveryPhase.Recovered, state.Phase);
        }

        [Fact]
        public void Evaluate_AtDeadlineAfterServerFault_KeepsServerCauseForExhaustion()
        {
            ServerRecoveryState state = CreateAwaitingFirstDecision();
            state.MarkServerFault();
            Assert.True(state.Evaluate(Deadline));
            Assert.Equal(ServerRecoveryPhase.Exhausted, state.Phase);
            Assert.True(state.HasServerFault);
        }

        [Fact]
        public void TryStartVerification_AfterServerFaultIncident_ClearsServerCause()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkServerFault();
            state.TryCancel();
            Assert.True(state.TryStartVerification(LaterIncidentAt));
            Assert.False(state.HasServerFault);
        }

        private ServerRecoveryState CreateRecoveringState()
        {
            ServerRecoveryState state = new ServerRecoveryState(_sender);
            state.TryStartVerification(DetectedAt);
            state.MarkUnreachable();

            return state;
        }

        private ServerRecoveryState CreateRestoringState()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.MarkReachable(true);

            return state;
        }

        private ServerRecoveryState CreateAwaitingFirstDecision()
        {
            ServerRecoveryState state = CreateRecoveringState();
            state.Evaluate(FirstWindowEnd);

            return state;
        }

        private void OnChanged(object sender, EventArgs eventArguments)
        {
            _changedCount++;
            _lastSender = sender;
        }
    }
}
