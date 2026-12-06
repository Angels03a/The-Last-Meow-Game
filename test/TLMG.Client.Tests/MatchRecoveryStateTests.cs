using System;
using TLMG.Client.Communication;
using TLMG.Client.UsersManagerReference;
using Xunit;

namespace TLMG.Client.Tests
{
    public class MatchRecoveryStateTests
    {
        private const long FirstDeadline = 1000L;
        private const long SecondDeadline = 2000L;
        private const int ExpectedChangeCount = 4;
        private readonly object _sender = new object();
        private int _changedCount;
        private int _endedCount;
        private object _lastSender;
        private MatchView _readyView;

        [Fact]
        public void Constructor_InitialState_HasNoRecovery()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            Assert.False(state.IsPending);
            Assert.False(state.IsExhausted);
            Assert.Null(state.Until);
            Assert.Null(state.LobbyUntil);
            Assert.Null(state.Context);
        }

        [Fact]
        public void Begin_WithContext_SetsDeadlineAndNotifies()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Context = new SessionRecovery();
            state.Changed += OnChanged;
            state.Begin(FirstDeadline);
            Assert.Equal(FirstDeadline, state.Until);
            Assert.True(state.IsPending);
            Assert.Null(state.Context);
            Assert.Equal(1, _changedCount);
            Assert.Same(_sender, _lastSender);
        }

        [Fact]
        public void Cancel_WithState_ClearsAllFieldsAndNotifiesOnce()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Begin(FirstDeadline);
            state.LobbyUntil = SecondDeadline;
            state.Context = new SessionRecovery();
            state.IsExhausted = true;
            state.Changed += OnChanged;
            state.Cancel();
            state.Cancel();
            Assert.Null(state.Until);
            Assert.Null(state.LobbyUntil);
            Assert.Null(state.Context);
            Assert.False(state.IsPending);
            Assert.False(state.IsExhausted);
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void Cancel_WithOnlyContext_ClearsWithoutNotification()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Context = new SessionRecovery();
            state.LobbyUntil = FirstDeadline;
            state.Changed += OnChanged;
            state.Cancel();
            Assert.Null(state.Context);
            Assert.Null(state.LobbyUntil);
            Assert.Equal(0, _changedCount);
        }

        [Fact]
        public void MarkExhaustedIfPending_WithPendingRecovery_SetsExhaustedAndNotifies()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Begin(FirstDeadline);
            state.Changed += OnChanged;
            state.Context = new SessionRecovery();
            state.LobbyUntil = SecondDeadline;
            state.MarkExhaustedIfPending();
            Assert.Null(state.Context);
            Assert.Null(state.LobbyUntil);
            Assert.Null(state.Until);
            Assert.False(state.IsPending);
            Assert.True(state.IsExhausted);
            Assert.Equal(1, _changedCount);
        }

        [Fact]
        public void MarkExhaustedIfPending_WithoutPendingRecovery_DoesNothing()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Changed += OnChanged;
            state.MarkExhaustedIfPending();
            Assert.False(state.IsExhausted);
            Assert.Equal(0, _changedCount);
        }

        [Fact]
        public void Complete_WithPendingRecovery_ClearsStateAndDeliversView()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            MatchView view = new MatchView();
            state.Begin(FirstDeadline);
            state.Context = new SessionRecovery();
            state.LobbyUntil = SecondDeadline;
            state.Changed += OnChanged;
            state.Ready += OnReady;
            state.Complete(view);
            Assert.False(state.IsPending);
            Assert.False(state.IsExhausted);
            Assert.Null(state.Context);
            Assert.Null(state.LobbyUntil);
            Assert.Equal(1, _changedCount);
            Assert.Same(view, _readyView);
            Assert.Same(_sender, _lastSender);
        }

        [Fact]
        public void NotifyContextEnded_WhenCalled_RaisesEvent()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.ContextEnded += OnContextEnded;
            state.NotifyContextEnded();
            Assert.Equal(1, _endedCount);
            Assert.Same(_sender, _lastSender);
        }

        [Fact]
        public void Begin_AfterExhaustionAndCancellation_StartsAnotherRecovery()
        {
            MatchRecoveryState state = new MatchRecoveryState(_sender);
            state.Changed += OnChanged;
            state.Begin(FirstDeadline);
            state.MarkExhaustedIfPending();
            state.Cancel();
            state.Begin(SecondDeadline);
            Assert.True(state.IsPending);
            Assert.False(state.IsExhausted);
            Assert.Equal(SecondDeadline, state.Until);
            Assert.Equal(ExpectedChangeCount, _changedCount);
        }

        private void OnChanged(object sender, EventArgs eventArguments)
        {
            _changedCount++;
            _lastSender = sender;
        }

        private void OnReady(object sender, ServerEventArgs<MatchView> args)
        {
            _readyView = args.Payload;
            _lastSender = sender;
        }

        private void OnContextEnded(object sender, EventArgs eventArguments)
        {
            _endedCount++;
            _lastSender = sender;
        }
    }
}
