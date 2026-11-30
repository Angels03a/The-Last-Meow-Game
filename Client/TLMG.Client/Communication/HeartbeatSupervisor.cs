using System;
using System.Diagnostics;
using System.Windows.Threading;

namespace TLMG.Client.Communication
{
    internal sealed class HeartbeatSupervisor
    {
        private const int HeartbeatTimerIntervalMilliseconds = 100;
        private const int RecoveryStepSpacingDivisor = 3;
        private const long NoScheduledHeartbeat = 0;

        private readonly Dispatcher _dispatcher;
        private readonly Stopwatch _clock;
        private readonly SessionState _session;
        private readonly HeartbeatMonitor _monitor;
        private readonly Action _checkModerationTimeout;
        private readonly Func<long, bool> _advanceRecovery;
        private readonly Action<long> _scheduleRecovery;
        private readonly Action _pulseNextActiveLink;
        private DispatcherTimer _timer;

        internal HeartbeatSupervisor(Dispatcher dispatcher, Stopwatch clock, SessionState session,
            HeartbeatMonitor monitor, Action checkModerationTimeout, Func<long, bool> advanceRecovery,
            Action<long> scheduleRecovery, Action pulseNextActiveLink)
        {
            _dispatcher = dispatcher;
            _clock = clock;
            _session = session;
            _monitor = monitor;
            _checkModerationTimeout = checkModerationTimeout;
            _advanceRecovery = advanceRecovery;
            _scheduleRecovery = scheduleRecovery;
            _pulseNextActiveLink = pulseNextActiveLink;
        }

        internal void Start()
        {
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
                {
                    Interval = TimeSpan.FromMilliseconds(HeartbeatTimerIntervalMilliseconds)
                };
                _timer.Tick += OnTick;
            }
            _timer.Start();
        }

        internal void Stop()
        {
            _timer?.Stop();
            _monitor.NextSendAt = NoScheduledHeartbeat;
        }

        private void OnTick(object sender, EventArgs eventArguments)
        {
            _checkModerationTimeout();

            if (!_session.HasSession)
            {
                _timer.Stop();
            }
            else if (_advanceRecovery(_clock.ElapsedMilliseconds))
            {
                long now = _clock.ElapsedMilliseconds;
                _monitor.NextSendAt = now + HeartbeatMonitor.SendSpacingMilliseconds;
                _scheduleRecovery(now + HeartbeatMonitor.IntervalMilliseconds / RecoveryStepSpacingDivisor);
            }
            else
            {
                _pulseNextActiveLink();
            }
        }
    }
}