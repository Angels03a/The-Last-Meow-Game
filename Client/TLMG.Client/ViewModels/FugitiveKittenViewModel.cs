using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.Presentation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public sealed class FugitiveKittenViewModel : ViewModelBase
    {
        private const int TickMilliseconds = 100;
        private const int ResultDisplayMilliseconds = 2800;
        private const int DeadlineRetryMilliseconds = 1000;
        private const int GlowLeadMilliseconds = 300;
        private const string RunSegmentKind = "Run";
        private const string StartSegmentKind = "Start";
        private const string EscapeSegmentKind = "Escape";
        private const string HideSegmentKind = "Hide";
        private const string TunnelSegmentKind = "Tunnel";
        private readonly INavigationManager _navigation;
        private readonly IMatchConnection _match;
        private readonly ILobbyConnection _lobby;
        private readonly Guid _matchId;
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _elapsed = Stopwatch.StartNew();
        private DateTime _snapshotServerUtc;
        private TimeSpan _elapsedAtSnapshot;
        private readonly RelayCommand _catchCommand;
        private FugitiveKittenView _kitten;
        private KittenSceneState _sceneState;
        private KittenColor _kittenColor = KittenColor.Orange;
        private int _remainingSeconds;
        private string _winnerNickname = string.Empty;
        private string _origin;
        private string _destination;
        private double _progress;
        private bool _isCatchAvailable;
        private bool _isConnected;
        private bool _isWaiting;
        private bool _isAlternatePose;
        private string _glowPoint;
        private bool _isCatchPending;
        private bool _isDeadlinePending;
        private bool _isActive;
        private bool _hasNavigated;
        private long _nextDeadlineCheck;
        private long? _resultAt;
        private string _recoveryMessage = string.Empty;

        internal FugitiveKittenViewModel(INavigationManager navigation, IMatchConnection match, ILobbyConnection lobby,
            Guid matchId)
        {
            _navigation = navigation;
            _match = match;
            _lobby = lobby;
            _matchId = matchId;
            _catchCommand = new RelayCommand(ExecuteCatchKitten, CanCatchKitten);
            RetryRecoveryCommand = new RelayCommand(_match.RetryMatchRecovery);
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(TickMilliseconds) };
            _timer.Tick += OnTimerTick;
        }

        public ICommand CatchKittenCommand => _catchCommand;
        public ICommand RetryRecoveryCommand { get; }
        public bool CanRetryRecovery => _match.IsMatchRecoveryExhausted;
        public string RecoveryMessage
        {
            get => _recoveryMessage;
            private set => SetProperty(ref _recoveryMessage, value);
        }

        public bool IsCatchAvailable
        {
            get => _isCatchAvailable;
            private set
            {
                if (SetProperty(ref _isCatchAvailable, value))
                {
                    _catchCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool IsConnected
        {
            get => _isConnected;
            private set
            {
                if (SetProperty(ref _isConnected, value))
                {
                    _catchCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool IsWaiting { get => _isWaiting; private set => SetProperty(ref _isWaiting, value); }
        public bool IsAlternatePose
        {
            get => _isAlternatePose;
            private set => SetProperty(ref _isAlternatePose, value);
        }

        public string GlowPoint { get => _glowPoint; private set => SetProperty(ref _glowPoint, value); }
        public KittenSceneState SceneState { get => _sceneState; private set => SetProperty(ref _sceneState, value); }
        public KittenColor KittenColor { get => _kittenColor; private set => SetProperty(ref _kittenColor, value); }
        public int RemainingSeconds
        {
            get => _remainingSeconds;
            private set => SetProperty(ref _remainingSeconds, value);
        }

        public string WinnerNickname { get => _winnerNickname; private set => SetProperty(ref _winnerNickname, value); }
        public string Origin { get => _origin; private set => SetProperty(ref _origin, value); }
        public string Destination { get => _destination; private set => SetProperty(ref _destination, value); }
        public double Progress { get => _progress; private set => SetProperty(ref _progress, value); }

        public void Activate()
        {
            if (!_isActive)
            {
                _isActive = true;
                _isCatchPending = false;
                _isDeadlinePending = false;
                _match.MatchViewChanged += OnMatchViewChanged;
                _match.MatchAvailabilityChanged += OnAvailabilityChanged;
                _match.RecoveryStateChanged += UpdateRecoveryDisplay;
                _match.FugitiveKittenCatchResultReceived += OnCatchResult;
                _match.FugitiveKittenDeadlineResultReceived += OnDeadlineResult;
                IsConnected = _match.IsMatchSubscribed;
                if (IsConnected)
                {
                    ApplyView(_match.CurrentMatchView);
                }
                UpdateRecoveryDisplay(this, EventArgs.Empty);
                if (!_match.IsMatchSubscribed && !_match.SubscribeToCurrentMatch())
                {
                    IsConnected = false;
                }
                _timer.Start();
            }
        }

        public void Deactivate()
        {
            if (_isActive)
            {
                _isActive = false;
                _timer.Stop();
                _match.MatchViewChanged -= OnMatchViewChanged;
                _match.MatchAvailabilityChanged -= OnAvailabilityChanged;
                _match.RecoveryStateChanged -= UpdateRecoveryDisplay;
                _match.FugitiveKittenCatchResultReceived -= OnCatchResult;
                _match.FugitiveKittenDeadlineResultReceived -= OnDeadlineResult;
            }
        }

        protected override void OnDisposed()
        {
            Deactivate();
            _timer.Tick -= OnTimerTick;
            base.OnDisposed();
        }

        private void OnMatchViewChanged(object sender, ServerEventArgs<MatchView> eventArguments)
        {
            ApplyView(eventArguments.Payload);
        }

        private void OnAvailabilityChanged(object sender, EventArgs eventArguments)
        {
            IsConnected = _match.IsMatchSubscribed;
            if (!IsConnected)
            {
                _isCatchPending = false;
                _isDeadlinePending = false;
                IsCatchAvailable = false;
            }
            UpdateRecoveryDisplay(this, EventArgs.Empty);
        }

        private void OnCatchResult(object sender, ServerEventArgs<OperationResult> eventArguments)
        {
            _isCatchPending = false;
            _catchCommand.NotifyCanExecuteChanged();
        }

        private void OnDeadlineResult(object sender, ServerEventArgs<OperationResult> eventArguments)
        {
            _isDeadlinePending = false;
        }

        private void ApplyView(MatchView view)
        {
            if (IsApplicableMatchView(view))
            {
                if (view.Phase == MatchRoundPhase.MatchFinished)
                {
                    NavigateToMatchResult(view);
                }
                else if (CanApplyKitten(view))
                {
                    ApplyKitten(view.FugitiveKitten);
                }
            }
        }

        private bool IsApplicableMatchView(MatchView view)
        {
            bool isApplicable = view != null && IsPendingNavigationOfMatch(view);

            return isApplicable;
        }

        private bool CanApplyKitten(MatchView view)
        {
            bool canApply = view.FugitiveKitten != null && !HasResultOrStaleKitten(view);

            return canApply;
        }

        private bool IsStaleResultDuringRecovery(FugitiveKittenView kitten)
        {
            bool isRecoveringOffline = !IsConnected && _match.IsMatchRecoveryPending;
            bool isStaleResult = isRecoveringOffline && kitten.KittenPhase != FugitiveKittenPhase.InProgress;

            return isStaleResult;
        }

        private void NavigateToMatchResult(MatchView view)
        {
            _hasNavigated = true;
            _navigation.NavigateToWithoutHistory(ScreenId.GameOver, view);
        }

        private void ApplyKitten(FugitiveKittenView kitten)
        {
            _kitten = kitten;
            _snapshotServerUtc = _kitten.ServerTimeUtc;
            TimeSpan snapshotAge = _match.CurrentMatchViewAge;
            if (snapshotAge < TimeSpan.Zero)
            {
                snapshotAge = TimeSpan.Zero;
            }

            _elapsedAtSnapshot = _elapsed.Elapsed - snapshotAge;
            ApplyKittenColor();

            if (_kitten.KittenPhase != FugitiveKittenPhase.InProgress)
            {
                RegisterResult();
            }

            UpdatePresentation();
        }

        private void ApplyKittenColor()
        {
            if (Enum.TryParse(_kitten.Color, out KittenColor color))
            {
                KittenColor = color;
            }
        }

        private void RegisterResult()
        {
            _resultAt = _elapsed.ElapsedMilliseconds;
            WinnerNickname = _kitten.WinnerNickname ?? string.Empty;
            SceneState = ResolveResultSceneState();
            IsCatchAvailable = false;
            IsWaiting = false;
            GlowPoint = null;
        }

        private KittenSceneState ResolveResultSceneState()
        {
            KittenSceneState resultSceneState;

            if (_kitten.KittenPhase == FugitiveKittenPhase.Escaped)
            {
                resultSceneState = KittenSceneState.Escaped;
            }
            else if (_kitten.WinnerUserId == _lobby.PlayerUserId)
            {
                resultSceneState = KittenSceneState.Caught;
            }
            else
            {
                resultSceneState = KittenSceneState.CaughtByOther;
            }

            return resultSceneState;
        }

        private void OnTimerTick(object sender, EventArgs eventArguments)
        {
            UpdateRecoveryDisplay(this, EventArgs.Empty);
            if (IsConnected && _kitten?.PausedAtUtc == null)
            {
                IsAlternatePose = !IsAlternatePose;
            }
            UpdatePresentation();
        }

        private void UpdateRecoveryDisplay(object sender, EventArgs eventArguments)
        {
            RecoveryMessage = MatchRecoveryMessageFormatter.Describe(_match);
            OnPropertyChanged(nameof(CanRetryRecovery));
        }

        private void UpdatePresentation()
        {
            if (_kitten != null && IsConnected)
            {
                if (_resultAt.HasValue)
                {
                    LeaveAfterResultDisplay();
                }
                else
                {
                    UpdateRunningPresentation();
                }
            }
        }

        private void LeaveAfterResultDisplay()
        {
            if (!_hasNavigated && _elapsed.ElapsedMilliseconds - _resultAt.Value >= ResultDisplayMilliseconds)
            {
                _hasNavigated = true;
                _navigation.NavigateToWithoutHistory(ScreenId.Gameplay);
            }
        }

        private void UpdateRunningPresentation()
        {
            DateTime referenceUtc = FindReferenceUtc();
            TimeSpan elapsedSinceReference = MeasureElapsedSinceReference();
            double referenceMilliseconds = (referenceUtc - _kitten.StartedAtUtc).TotalMilliseconds;
            double milliseconds = referenceMilliseconds + elapsedSinceReference.TotalMilliseconds;
            RemainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _kitten.ExpiresAtUtc, referenceUtc, elapsedSinceReference);
            KittenSegmentView segment = FindSegment(milliseconds);

            if (segment != null)
            {
                ApplySegment(segment, milliseconds);
            }
            else
            {
                IsCatchAvailable = false;
                GlowPoint = null;
            }

            IsWaiting = milliseconds >= (_kitten.ExpiresAtUtc - _kitten.StartedAtUtc).TotalMilliseconds;
            RequestDeadlineCheckIfDue();
        }

        private DateTime FindReferenceUtc()
        {
            DateTime referenceUtc = _kitten.PausedAtUtc ?? _snapshotServerUtc;

            return referenceUtc;
        }

        private TimeSpan MeasureElapsedSinceReference()
        {
            TimeSpan elapsedSinceReference = TimeSpan.Zero;

            if (!_kitten.PausedAtUtc.HasValue)
            {
                TimeSpan elapsedNow = _elapsed.Elapsed;
                elapsedSinceReference = TimeSpan.MaxValue;
                if (_elapsedAtSnapshot >= TimeSpan.Zero || elapsedNow <= TimeSpan.MaxValue + _elapsedAtSnapshot)
                {
                    elapsedSinceReference = elapsedNow - _elapsedAtSnapshot;
                }
            }

            return elapsedSinceReference;
        }

        private KittenSegmentView FindSegment(double milliseconds)
        {
            KittenSegmentView segment = _kitten.Segments?.FirstOrDefault(routeSegment =>
                milliseconds >= routeSegment.StartMilliseconds && milliseconds < routeSegment.EndMilliseconds);

            return segment;
        }

        private void ApplySegment(KittenSegmentView segment, double milliseconds)
        {
            Origin = segment.Origin;
            Destination = segment.Destination;
            Progress = CalculateProgress(segment, milliseconds);
            SceneState = ResolveSegmentSceneState(segment.Kind);
            IsCatchAvailable = segment.IsCatchable && !_kitten.PausedAtUtc.HasValue;
            GlowPoint = ResolveGlowPoint(segment, milliseconds);
        }

        private static double CalculateProgress(KittenSegmentView segment, double milliseconds)
        {
            double progress = Math.Max(0, Math.Min(1, (milliseconds - segment.StartMilliseconds)
                / (segment.EndMilliseconds - segment.StartMilliseconds)));

            return progress;
        }

        private static KittenSceneState ResolveSegmentSceneState(string segmentKind)
        {
            KittenSceneState segmentSceneState;

            if (segmentKind == RunSegmentKind)
            {
                segmentSceneState = KittenSceneState.Running;
            }
            else if (segmentKind == StartSegmentKind)
            {
                segmentSceneState = KittenSceneState.Intro;
            }
            else if (segmentKind == EscapeSegmentKind)
            {
                segmentSceneState = KittenSceneState.Leaving;
            }
            else
            {
                segmentSceneState = KittenSceneState.Hidden;
            }

            return segmentSceneState;
        }

        private static string ResolveGlowPoint(KittenSegmentView segment, double milliseconds)
        {
            string glowPoint = null;

            if (!segment.IsCatchable && IsHiddenSegment(segment) && IsNearSegmentEnd(segment, milliseconds))
            {
                glowPoint = segment.Destination;
            }

            return glowPoint;
        }

        private static bool IsHiddenSegment(KittenSegmentView segment)
        {
            return segment.Kind == HideSegmentKind || segment.Kind == TunnelSegmentKind;
        }

        private static bool IsNearSegmentEnd(KittenSegmentView segment, double milliseconds)
        {
            return segment.EndMilliseconds - milliseconds <= GlowLeadMilliseconds;
        }

        private void RequestDeadlineCheckIfDue()
        {
            if (_isDeadlinePending && _elapsed.ElapsedMilliseconds >= _nextDeadlineCheck)
            {
                _isDeadlinePending = false;
            }

            if (IsAwaitingDeadline() && IsConnected && IsDeadlineCheckDue())
            {
                _isDeadlinePending = _match.CheckFugitiveKittenDeadline();
                _nextDeadlineCheck = _elapsed.ElapsedMilliseconds + DeadlineRetryMilliseconds;
            }
        }

        private bool IsAwaitingDeadline()
        {
            return _kitten.PausedAtUtc.HasValue || IsWaiting;
        }

        private bool IsDeadlineCheckDue()
        {
            return !_isDeadlinePending && _elapsed.ElapsedMilliseconds >= _nextDeadlineCheck;
        }

        private bool CanCatchKitten() => IsConnected && IsCatchAvailable && !HasPendingOrResolvedCatch();

        private void ExecuteCatchKitten()
        {
            _isCatchPending = _match.TryCatchFugitiveKitten();
            _catchCommand.NotifyCanExecuteChanged();
        }

        private bool IsPendingNavigationOfMatch(MatchView view)
        {
            return view.MatchId == _matchId && !_hasNavigated;
        }

        private bool HasResultOrStaleKitten(MatchView view)
        {
            return _resultAt.HasValue || IsStaleResultDuringRecovery(view.FugitiveKitten);
        }

        private bool HasPendingOrResolvedCatch()
        {
            return _isCatchPending || _resultAt.HasValue;
        }
    }
}