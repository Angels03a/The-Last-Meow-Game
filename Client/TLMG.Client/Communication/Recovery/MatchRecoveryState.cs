using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchRecoveryState
    {
        private readonly object _eventSender;

        internal MatchRecoveryState(object eventSender)
        {
            _eventSender = eventSender;
        }

        internal event EventHandler Changed;
        internal event EventHandler<ServerEventArgs<MatchView>> Ready;
        internal event EventHandler ContextEnded;

        internal long? Until { get; private set; }
        internal long? LobbyUntil { get; set; }
        internal SessionRecovery Context { get; set; }
        internal bool IsPending { get { return Until.HasValue; } }
        internal bool IsExhausted { get; set; }

        internal void Begin(long until)
        {
            Until = until;
            Context = null;
            Changed?.Invoke(_eventSender, EventArgs.Empty);
        }

        internal void Cancel()
        {
            bool hasStateChanged = Until.HasValue || IsExhausted;
            Until = null;
            LobbyUntil = null;
            Context = null;
            IsExhausted = false;
            if (hasStateChanged)
            {
                Changed?.Invoke(_eventSender, EventArgs.Empty);
            }
        }

        internal void MarkExhaustedIfPending()
        {
            if (Until.HasValue)
            {
                Until = null;
                Context = null;
                LobbyUntil = null;
                IsExhausted = true;
                Changed?.Invoke(_eventSender, EventArgs.Empty);
            }
        }

        internal void Complete(MatchView view)
        {
            Cancel();
            Ready?.Invoke(_eventSender, new ServerEventArgs<MatchView>(view));
        }

        internal void NotifyContextEnded()
        {
            ContextEnded?.Invoke(_eventSender, EventArgs.Empty);
        }
    }
}