using System;
using System.Collections.Generic;

namespace TLMG.Client.Navigation
{
    public class NavigationManager : INavigationManager
    {
        private const int EmptyHistoryCount = 0;

        private readonly INavigationHost _host;
        private readonly Stack<ScreenEntry> _history;
        private ScreenEntry _currentEntry;

        public NavigationManager(INavigationHost host)
        {
            _host = host;
            _history = new Stack<ScreenEntry>();
        }

        public IScreenFactory ScreenFactory { get; set; }

        internal object CurrentView => _currentEntry?.View;

        public void NavigateTo(ScreenId screenId)
        {
            NavigateTo(screenId, null);
        }

        public void NavigateTo(ScreenId screenId, object parameter)
        {
            Show(ScreenFactory.Create(screenId, parameter), true);
        }

        public void NavigateToWithoutHistory(ScreenId screenId)
        {
            NavigateToWithoutHistory(screenId, null);
        }

        public void NavigateToWithoutHistory(ScreenId screenId, object parameter)
        {
            Show(ScreenFactory.Create(screenId, parameter), false);
        }

        public void GoBack()
        {
            if (_history.Count > EmptyHistoryCount)
            {
                ScreenEntry previousEntry = _history.Pop();
                DisposeEntry(_currentEntry);
                _currentEntry = previousEntry;
                _host.CurrentScreen = previousEntry.View;
            }
            else
            {
                NavigateToWithoutHistory(ScreenId.MainMenu);
            }
        }

        public void ClearHistory()
        {
            foreach (ScreenEntry historyEntry in _history)
            {
                DisposeEntry(historyEntry);
            }

            _history.Clear();
        }

        public void ShowExistingScreen(object view, bool canSaveInHistory)
        {
            Show(new ScreenEntry(view, null), canSaveInHistory);
        }

        private void Show(ScreenEntry newEntry, bool isHistoryEntryRequested)
        {
            if (newEntry != null && newEntry.View != null)
            {
                if (_currentEntry != null)
                {
                    if (isHistoryEntryRequested)
                    {
                        _history.Push(_currentEntry);
                    }
                    else
                    {
                        DisposeEntry(_currentEntry);
                    }
                }

                _currentEntry = newEntry;
                _host.CurrentScreen = newEntry.View;
            }
        }

        private void DisposeEntry(ScreenEntry screenEntry)
        {
            if (screenEntry != null && screenEntry.ViewModel is IDisposable disposableViewModel)
            {
                disposableViewModel.Dispose();
            }
        }
    }
}