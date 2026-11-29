using System;
using System.Diagnostics;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchState
    {
        private readonly Stopwatch _confirmationClock;
        private readonly Stopwatch _viewAge = new Stopwatch();
        private bool _subscriptionAccepted;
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
            _subscriptionAccepted = true;
        }

        internal bool BufferView(MatchView view)
        {
            bool isVersionCompatible = CurrentView == null || view.Version >= CurrentView.Version;
            bool isNewerThanPending = MatchViewVersionHelper.ShouldDisplay(_pendingView, view);
            bool shouldBuffer = IsSubscriptionPending() && isVersionCompatible && isNewerThanPending;

            if (shouldBuffer)
            {
                _pendingView = view;
            }

            return shouldBuffer;
        }

        internal MatchView ConfirmSubscription()
        {
            MatchView confirmedView = null;

            if (_subscriptionAccepted && _pendingView != null)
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
            bool shouldDisplay = MatchViewVersionHelper.ShouldDisplay(CurrentView, view);

            if (shouldDisplay)
            {
                CurrentView = view;
                _viewAge.Restart();
            }

            return shouldDisplay;
        }

        internal void ResetSubscription()
        {
            IsSubscribed = false;
            SubscriptionUntil = null;
            _subscriptionAccepted = false;
            _pendingView = null;
        }

        internal void ClearView()
        {
            CurrentView = null;
            _viewAge.Reset();
        }
    }
}