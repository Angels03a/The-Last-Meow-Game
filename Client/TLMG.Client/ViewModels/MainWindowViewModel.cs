using System;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;

namespace TLMG.Client.ViewModels
{
    public class MainWindowViewModel : ViewModelBase, INavigationHost
    {
        private const string RecoveryTitleKey = "Recovery_GeneralTitle";
        private const string ConnectingKey = "Recovery_Connecting";
        private const string ContinueWaitingKey = "Recovery_ContinueWaitingQuestion";
        private const string RestoringContextKey = "Recovery_RestoringContext";
        private const string ServerFaultKey = "Recovery_ServerFault";
        private const string MatchNotRecoveredKey = "Recovery_MatchNotRecovered";
        private const string RemainingSecondsKey = "Recovery_RemainingSeconds";
        private const string RestoredKey = "Recovery_Restored";
        private const string RestoredIcon = "✓";

        private readonly ServerConnectionManager _connection;
        private object _currentScreen;
        private bool _isServerRecoveryVisible;
        private bool _isServerRecoveryDecisionVisible;
        private bool _isServerRecoveryStopVisible;
        private string _serverRecoveryMessage;
        private string _serverRecoveryCountdown;
        private GameNotification _serverRecoveryNotification;

        internal MainWindowViewModel(ServerConnectionManager connection)
        {
            _connection = connection;
            StopServerRecoveryCommand = new RelayCommand(ExecuteStopServerRecovery);
            ContinueServerRecoveryCommand = new RelayCommand(ExecuteContinueServerRecovery);
        }

        public object CurrentScreen
        {
            get { return _currentScreen; }
            set { SetProperty(ref _currentScreen, value); }
        }

        public ICommand StopServerRecoveryCommand { get; }

        public ICommand ContinueServerRecoveryCommand { get; }

        public bool IsServerRecoveryVisible
        {
            get { return _isServerRecoveryVisible; }
            private set
            {
                if (SetProperty(ref _isServerRecoveryVisible, value))
                {
                    OnPropertyChanged(nameof(IsScreenInteractive));
                }
            }
        }

        public bool IsScreenInteractive
        {
            get { return !_isServerRecoveryVisible; }
        }

        public bool IsServerRecoveryDecisionVisible
        {
            get { return _isServerRecoveryDecisionVisible; }
            private set { SetProperty(ref _isServerRecoveryDecisionVisible, value); }
        }

        public bool IsServerRecoveryStopVisible
        {
            get { return _isServerRecoveryStopVisible; }
            private set { SetProperty(ref _isServerRecoveryStopVisible, value); }
        }

        public string ServerRecoveryMessage
        {
            get { return _serverRecoveryMessage; }
            private set { SetProperty(ref _serverRecoveryMessage, value); }
        }

        public string ServerRecoveryCountdown
        {
            get { return _serverRecoveryCountdown; }
            private set { SetProperty(ref _serverRecoveryCountdown, value); }
        }

        public GameNotification ServerRecoveryNotification
        {
            get { return _serverRecoveryNotification; }
            private set { SetProperty(ref _serverRecoveryNotification, value); }
        }

        internal void RefreshServerRecovery()
        {
            ServerRecoveryPhase phase = _connection.ServerRecoveryPhase;
            bool isDecisionPending = phase == ServerRecoveryPhase.AwaitingDecision;
            bool isRunningRecovery = phase == ServerRecoveryPhase.Recovering
                || phase == ServerRecoveryPhase.Restoring;
            bool isRecoveryVisible = isDecisionPending || isRunningRecovery;
            IsServerRecoveryVisible = isRecoveryVisible;
            IsServerRecoveryDecisionVisible = isDecisionPending;
            IsServerRecoveryStopVisible = isRecoveryVisible && !isDecisionPending;
            ServerRecoveryMessage = DescribeServerRecovery(phase);
            ServerRecoveryCountdown = string.Format(LanguageManager.FindText(RemainingSecondsKey),
                _connection.ServerRecoveryRemainingSeconds);
        }

        internal void ShowServerRecoveryRestored()
        {
            ServerRecoveryNotification = new GameNotification
            {
                TitleKey = RecoveryTitleKey,
                BodyKey = RestoredKey,
                Icon = RestoredIcon,
                IsSuccess = true
            };
        }

        private string DescribeServerRecovery(ServerRecoveryPhase phase)
        {
            string messageKey = ConnectingKey;

            if (phase == ServerRecoveryPhase.AwaitingDecision)
            {
                messageKey = ContinueWaitingKey;
            }
            else if (phase == ServerRecoveryPhase.Restoring)
            {
                messageKey = RestoringContextKey;
            }
            else if (_connection.HasServerRecoveryServerFault)
            {
                messageKey = ServerFaultKey;
            }

            string message = LanguageManager.FindText(messageKey);

            if (_connection.HasServerRecoveryLostMatch)
            {
                message = LanguageManager.FindText(MatchNotRecoveredKey) + Environment.NewLine + message;
            }

            return message;
        }

        private void ExecuteStopServerRecovery()
        {
            _connection.StopServerRecovery();
        }

        private void ExecuteContinueServerRecovery()
        {
            _connection.ContinueServerRecovery();
        }
    }
}