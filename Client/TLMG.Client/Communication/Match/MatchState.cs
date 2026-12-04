using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchState
    {
        private readonly Stopwatch _confirmationClock;
        private readonly Stopwatch _viewAge = new Stopwatch();
        private bool _isSubscriptionAccepted;
        private MatchView _pendingView;

        internal MatchState(Stopwatch confirmationClock)
        {
            _confirmationClock = confirmationClock;
        }

        internal long? SubscriptionUntil { get; private set; }

        internal bool IsSubscribed { get; private set; }

        internal MatchView CurrentView { get; private set; }

        internal TimeSpan ViewAge { get { return _viewAge.Elapsed; } }

        internal void BeginSubscription(long confirmationDeadline)
        {
            SubscriptionUntil = confirmationDeadline;
        }

        internal bool IsSubscriptionPending()
        {
            bool isPending = SubscriptionUntil.HasValue
                && _confirmationClock.ElapsedMilliseconds < SubscriptionUntil.Value;

            return isPending;
        }

        internal void AcceptSubscription()
        {
            _isSubscriptionAccepted = true;
        }

        internal bool BufferView(MatchView view)
        {
            bool isVersionCompatible = CurrentView == null || view.Version >= CurrentView.Version;
            bool isNewerThanPending = MatchViewVersionHelper.ShouldDisplay(_pendingView, view);
            bool canBufferView = IsSubscriptionPending() && isVersionCompatible && isNewerThanPending;

            if (canBufferView)
            {
                _pendingView = view;
            }

            return canBufferView;
        }

        internal MatchView ConfirmSubscription()
        {
            MatchView confirmedView = null;

            if (_isSubscriptionAccepted && _pendingView != null)
            {
                confirmedView = _pendingView;
                _pendingView = null;
                SubscriptionUntil = null;
                IsSubscribed = true;
            }

            return confirmedView;
        }

        internal bool ApplyView(MatchView view)
        {
            bool canDisplayView = MatchViewVersionHelper.ShouldDisplay(CurrentView, view);

            if (canDisplayView)
            {
                CurrentView = view;
                _viewAge.Restart();
            }

            return canDisplayView;
        }

        internal void ResetSubscription()
        {
            IsSubscribed = false;
            SubscriptionUntil = null;
            _isSubscriptionAccepted = false;
            _pendingView = null;
        }

        internal void ClearView()
        {
            CurrentView = null;
            _viewAge.Reset();
        }
    }
}