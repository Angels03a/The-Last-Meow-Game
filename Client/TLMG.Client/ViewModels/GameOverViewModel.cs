using System;
using System.Collections.Generic;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public class GameOverViewModel : ViewModelBase
    {
        private const int NoWinnerUserId = 0;
        private const string VictoryTitleKey = "GameOver_VictoryNoticeTitle";
        private const string VictoryBodyKey = "GameOver_VictoryNoticeBody";
        private const string VictoryIcon = "★";

        private readonly INavigationManager _navigationManager;
        private readonly ILobbyConnection _lobbyConnection;
        private readonly IDialogManager _dialogManager;
        private readonly RelayCommand _mainMenuCommand;
        private readonly Guid? _finishedMatchId;
        private bool _isLeavingMatch;
        private bool _isDisposed;

        public GameOverViewModel(
            INavigationManager navigationManager,
            ILobbyConnection lobbyConnection,
            IDialogManager dialogManager,
            MatchView finishedMatch)
        {
            _navigationManager = navigationManager;
            _lobbyConnection = lobbyConnection;
            _dialogManager = dialogManager;
            _finishedMatchId = finishedMatch?.MatchId;

            MatchPlayerView winner = FindWinner(finishedMatch);
            WinnerName = string.Empty;
            WinnerAvatarEmoji = string.Empty;

            if (winner != null)
            {
                WinnerName = DisplayNameHelper.Resolve(winner.UserId, winner.Nickname);
                WinnerAvatarEmoji = AvatarCatalog.FindEmoji(winner.AvatarKey);
            }

            HasEndedByCollectiveAbandonment = finishedMatch != null && IsFinishedWithoutWinner(finishedMatch);
            Standings = finishedMatch?.FinalStandings;
            StandingEntries = CreateStandingEntries(Standings);

            if (!string.IsNullOrWhiteSpace(WinnerName))
            {
                Notification = new GameNotification
                {
                    TitleKey = VictoryTitleKey,
                    BodyKey = VictoryBodyKey,
                    Subject = WinnerName,
                    Icon = VictoryIcon,
                    IsSuccess = true
                };
            }

            _mainMenuCommand = new RelayCommand(ExecuteMainMenu, CanExecuteMainMenu);
            _lobbyConnection.FinishedMatchLeaveResultReceived += OnFinishedMatchLeaveResultReceived;
        }

        public GameNotification Notification { get; }

        public ICommand MainMenuCommand => _mainMenuCommand;

        public string WinnerName { get; }

        public string WinnerAvatarEmoji { get; }

        public bool HasEndedByCollectiveAbandonment { get; }

        public MatchStandingView[] Standings { get; }

        public IReadOnlyList<StandingEntry> StandingEntries { get; }

        public bool HasStandings => Standings != null;

        protected override void OnDisposed()
        {
            _isDisposed = true;
            _lobbyConnection.FinishedMatchLeaveResultReceived -= OnFinishedMatchLeaveResultReceived;
            base.OnDisposed();
        }

        private static MatchPlayerView FindWinner(MatchView finishedMatch)
        {
            MatchPlayerView winner = null;

            bool hasPlayerList = finishedMatch != null && finishedMatch.Players != null;

            if (hasPlayerList
                && finishedMatch.WinnerUserId != NoWinnerUserId)
            {
                foreach (MatchPlayerView player in finishedMatch.Players)
                {
                    if (player != null && player.UserId == finishedMatch.WinnerUserId)
                    {
                        winner = player;
                    }
                }
            }

            return winner;
        }

        private static IReadOnlyList<StandingEntry> CreateStandingEntries(MatchStandingView[] standings)
        {
            List<StandingEntry> entries = new List<StandingEntry>();

            if (standings != null)
            {
                foreach (MatchStandingView standing in standings)
                {
                    entries.Add(new StandingEntry
                    {
                        Position = standing.Position,
                        DisplayName = DisplayNameHelper.Resolve(standing.UserId, standing.Nickname),
                        Points = standing.Points
                    });
                }
            }

            return entries.AsReadOnly();
        }

        private bool CanExecuteMainMenu()
        {
            bool canExecuteMainMenu = !_isLeavingMatch && !_isDisposed;

            return canExecuteMainMenu;
        }

        private void ExecuteMainMenu()
        {
            if (CanExecuteMainMenu())
            {
                if (!_finishedMatchId.HasValue && _lobbyConnection.CurrentRoom == null)
                {
                    NavigateToMainMenu();
                }
                else
                {
                    SetLeavingMatchState(true);
                    bool wasLeaveSent = _finishedMatchId.HasValue
                        && _lobbyConnection.LeaveFinishedMatch(_finishedMatchId.Value);

                    bool canHandleLeaveFailure = !wasLeaveSent && !_isDisposed;

                    if (canHandleLeaveFailure && _isLeavingMatch)
                    {
                        SetLeavingMatchState(false);
                        _dialogManager.ShowError(ErrorMessageHelper.UnexpectedErrorKey);
                    }
                }
            }
        }

        private void OnFinishedMatchLeaveResultReceived(
            object sender, ServerEventArgs<OperationResult> eventArguments)
        {
            if (_isLeavingMatch && !_isDisposed)
            {
                SetLeavingMatchState(false);
                OperationResult leaveConfirmation = eventArguments.Payload;

                if (leaveConfirmation != null && leaveConfirmation.IsSuccess)
                {
                    NavigateToMainMenu();
                }
                else
                {
                    _dialogManager.ShowError(leaveConfirmation?.ErrorKey ?? ErrorMessageHelper.UnexpectedErrorKey);
                }
            }
        }

        private void SetLeavingMatchState(bool isLeavingMatch)
        {
            _isLeavingMatch = isLeavingMatch;
            _mainMenuCommand.NotifyCanExecuteChanged();
        }

        private void NavigateToMainMenu()
        {
            _navigationManager.ClearHistory();
            _navigationManager.NavigateToWithoutHistory(ScreenId.MainMenu);
        }

        private static bool IsFinishedWithoutWinner(MatchView finishedMatch)
        {
            return finishedMatch.Phase == MatchRoundPhase.MatchFinished
                && finishedMatch.WinnerUserId == NoWinnerUserId;
        }
    }
}