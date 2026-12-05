using System;
using System.Diagnostics;
using System.Windows.Threading;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LobbyCountdown
    {
        private const int CountdownRefreshMilliseconds = 100;
        private const int NoCountdownSeconds = 0;
        private const int NoRoomId = 0;
        private const long NoCountdownId = 0;

        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _elapsed = new Stopwatch();
        private TimeSpan _remainingAtReceipt;
        private int _roomId;
        private bool _hasRequestedMatchStart;
        private bool _hasRetriedStart;
        private bool _isRetryScheduled;
        private bool _hasReportedExhaustedStart;

        public LobbyCountdown()
        {
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(CountdownRefreshMilliseconds)
            };
            _timer.Tick += OnCountdownTick;
        }

        public event EventHandler Changed;

        public event EventHandler<ServerEventArgs<long>> StartRequested;

        public bool IsVisible { get; private set; }

        public long CountdownId { get; private set; }

        public int SecondsRemaining { get; private set; }

        public void ApplyRoom(LobbyRoom lobbyRoom)
        {
            bool hasRoomCountdown = lobbyRoom != null && lobbyRoom.CountdownEndsAtUtc.HasValue;
            bool hasActiveCountdown = hasRoomCountdown && !lobbyRoom.InGame;

            if (!hasActiveCountdown)
            {
                ResetTimerForMatchStart();
            }
            else
            {
                bool isSameGeneration = _roomId == lobbyRoom.RoomId && CountdownId == lobbyRoom.CountdownId;

                if (!isSameGeneration)
                {
                    ResetTimerForMatchStart();
                    _roomId = lobbyRoom.RoomId;
                    CountdownId = lobbyRoom.CountdownId;
                }

                IsVisible = true;
                if (!_hasRequestedMatchStart)
                {
                    StartInterval(lobbyRoom.CountdownEndsAtUtc.Value - lobbyRoom.ServerTimeUtc);
                }

                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool ApplyMatchStartResult(MatchStartAuthorization matchStartRequestResult)
        {
            bool hasExhaustedMatchStart = false;

            if (IsPendingCurrentResponse(matchStartRequestResult))
            {
                if (!_hasRetriedStart)
                {
                    ScheduleMatchStartRetry(matchStartRequestResult);
                }
                else if (!_hasReportedExhaustedStart)
                {
                    _hasReportedExhaustedStart = true;
                    hasExhaustedMatchStart = true;
                }
            }

            return hasExhaustedMatchStart;
        }

        public void ResetTimerForMatchStart()
        {
            _timer.Stop();
            _elapsed.Reset();
            IsVisible = false;
            SecondsRemaining = NoCountdownSeconds;
            _roomId = NoRoomId;
            CountdownId = NoCountdownId;
            _hasRequestedMatchStart = false;
            _hasRetriedStart = false;
            _isRetryScheduled = false;
            _hasReportedExhaustedStart = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private bool IsPendingCurrentResponse(MatchStartAuthorization matchStartRequestResult)
        {
            bool isPendingCurrentResponse = false;

            if (matchStartRequestResult != null)
            {
                bool hasSuccessfulRoom = matchStartRequestResult.IsSuccess && matchStartRequestResult.Room != null;

                if (hasSuccessfulRoom)
                {
                    bool isCurrentResponse = IsCurrentCountdownResponse(matchStartRequestResult.Room);
                    bool hasRetryInterval = matchStartRequestResult.RetryAfterSeconds > NoCountdownSeconds;
                    bool isAwaitingResponse = _hasRequestedMatchStart && !_isRetryScheduled;
                    isPendingCurrentResponse = isCurrentResponse && hasRetryInterval && isAwaitingResponse;
                }
            }

            return isPendingCurrentResponse;
        }

        private void ScheduleMatchStartRetry(MatchStartAuthorization matchStartRequestResult)
        {
            LobbyRoom lobbyRoom = matchStartRequestResult.Room;
            TimeSpan retryDelay = TimeSpan.FromSeconds(matchStartRequestResult.RetryAfterSeconds);
            TimeSpan serverRemaining = lobbyRoom.CountdownEndsAtUtc.Value - lobbyRoom.ServerTimeUtc;

            if (serverRemaining > retryDelay)
            {
                retryDelay = serverRemaining;
            }

            _hasRetriedStart = true;
            _isRetryScheduled = true;
            StartInterval(retryDelay);
        }

        private bool IsCurrentCountdownResponse(LobbyRoom lobbyRoom)
        {
            bool isCurrentGeneration = lobbyRoom.RoomId == _roomId && lobbyRoom.CountdownId == CountdownId;
            bool isActiveResponse = !lobbyRoom.InGame && lobbyRoom.CountdownEndsAtUtc.HasValue;
            bool isCurrentResponse = isCurrentGeneration && isActiveResponse && IsVisible;

            return isCurrentResponse;
        }

        private void StartInterval(TimeSpan remaining)
        {
            _remainingAtReceipt = remaining;
            _elapsed.Restart();
            UpdateSecondsRemaining();
            _timer.Start();
        }

        private void UpdateSecondsRemaining()
        {
            double remainingSeconds = (_remainingAtReceipt - _elapsed.Elapsed).TotalSeconds;
            SecondsRemaining = (int)Math.Ceiling(Math.Max(NoCountdownSeconds, remainingSeconds));
        }

        private void OnCountdownTick(object sender, EventArgs eventArguments)
        {
            UpdateSecondsRemaining();
            Changed?.Invoke(this, EventArgs.Empty);

            if (SecondsRemaining == NoCountdownSeconds)
            {
                _timer.Stop();
                bool canRequestStart = !_hasRequestedMatchStart || _isRetryScheduled;

                if (canRequestStart)
                {
                    _hasRequestedMatchStart = true;
                    _isRetryScheduled = false;
                    StartRequested?.Invoke(this, new ServerEventArgs<long>(CountdownId));
                }
            }
        }
    }
}