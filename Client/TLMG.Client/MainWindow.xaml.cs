using System;
using System.Windows;
using System.Windows.Controls;

using log4net;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;
using TLMG.Client.ViewModels;
using TLMG.Client.Views;

namespace TLMG.Client
{
    public partial class MainWindow : Window
    {
        private const string RoomInvitationTitleKey = "Common_RoomInvitationTitle";
        private const string RoomInvitationMessageFormatKey = "Common_RoomInvitationMessageFormat";
        private const string ErrorTitleKey = "Common_ErrorTitle";
        private const string MessageTitleKey = "MainWindow_Title";
        private const string PlayerExpelledMessageKey = "Moderation_PlayerExpelledMessage";
        private const string MatchResultsUnconfirmedKey = "GameOver_ResultsUnconfirmed";
        private const int NoRoomId = 0;
        private const int NoInvitationId = 0;
        private static readonly ILog _log = LogManager.GetLogger(typeof(MainWindow));

        private readonly MatchScreenNavigation _matchNavigation;
        private readonly MainWindowViewModel _viewModel;
        private bool _isInvitationDialogOpen;
        private ServerRecoveryPhase _serverRecoveryPhase;

        public MainWindow(MainWindowViewModel mainWindowViewModel)
        {
            InitializeComponent();
            DataContext = mainWindowViewModel;
            _viewModel = mainWindowViewModel;
            _matchNavigation = new MatchScreenNavigation(ServerConnection, Navigation);
            ServerConnection.ConnectionLost += OnServerConnectionLost;
            ServerConnection.ServerRecoveryChanged += OnServerRecoveryChanged;
            ServerConnection.RoomInvitationReceived += OnRoomInvitationReceived;
            ServerConnection.AcceptInvitationResultReceived += OnAcceptInvitationResultReceived;
            ServerConnection.EnterLobbyResultReceived += OnEnterLobbyResultReceived;
            ServerConnection.LobbyRoomChanged += _matchNavigation.OnAuthorizedRoomChanged;
            ServerConnection.MatchRecoveryReady += _matchNavigation.OnMatchRecoveryReady;
            ServerConnection.MatchContextEnded += _matchNavigation.OnMatchContextEnded;
            ServerConnection.Moderation.PlayerExpelled += OnPlayerExpelled;
            ServerConnection.ChatErrorReceived += OnChatErrorReceived;
            Closed += OnMainWindowClosed;
            LoadingScreen loadingScreen = new LoadingScreen();
            loadingScreen.LoadingCompleted += OnLoadingCompleted;
            ShowScreen(loadingScreen, false);
        }

        private static ServerConnectionManager ServerConnection => ((App)Application.Current).ServerConnection;

        private static NavigationManager Navigation => ((App)Application.Current).Navigation;

        public void ShowScreen(UserControl newScreen, bool canSaveInHistory = true)
        {
            Navigation.ShowExistingScreen(newScreen, canSaveInHistory);
        }

        public void ClearHistory()
        {
            Navigation.ClearHistory();
        }

        private void OnMainWindowClosed(object sender, EventArgs eventArguments)
        {
            ServerConnection.ChatErrorReceived -= OnChatErrorReceived;
            ServerConnection.LobbyRoomChanged -= _matchNavigation.OnAuthorizedRoomChanged;
            ServerConnection.MatchRecoveryReady -= _matchNavigation.OnMatchRecoveryReady;
            ServerConnection.MatchContextEnded -= _matchNavigation.OnMatchContextEnded;
            ServerConnection.Moderation.PlayerExpelled -= OnPlayerExpelled;
            ServerConnection.ConnectionLost -= OnServerConnectionLost;
            ServerConnection.ServerRecoveryChanged -= OnServerRecoveryChanged;
            ServerConnection.RoomInvitationReceived -= OnRoomInvitationReceived;
            ServerConnection.AcceptInvitationResultReceived -= OnAcceptInvitationResultReceived;
            ServerConnection.EnterLobbyResultReceived -= OnEnterLobbyResultReceived;
        }

        private void OnLoadingCompleted(object sender, EventArgs eventArguments)
        {
            LoadingScreen loadingScreen = sender as LoadingScreen;

            if (loadingScreen != null)
            {
                loadingScreen.LoadingCompleted -= OnLoadingCompleted;

                if (ReferenceEquals(Navigation.CurrentView, loadingScreen))
                {
                    Navigation.NavigateToWithoutHistory(ScreenId.Login);
                }
            }
        }

        private void OnServerConnectionLost(object sender, ServerEventArgs<string> eventArguments)
        {
            string messageKey = eventArguments.Payload;

            bool isSessionUnavailable = messageKey == SessionState.InvalidSessionErrorKey
                || messageKey == ServerRecovery.ExhaustedMessageKey;

            if (Navigation.CurrentView is GameOverScreen && isSessionUnavailable)
            {
                messageKey = MatchResultsUnconfirmedKey;
            }

            _matchNavigation.Reset();
            Navigation.NavigateToWithoutHistory(ScreenId.Login);
            Navigation.ClearHistory();

            Dispatcher.BeginInvoke(new Action<string>(ShowConnectionLostNotice),
                messageKey);
        }

        private static void ShowConnectionLostNotice(string messageKey)
        {
            DialogManager.ShowDialog(GameDialogFactory.CreateNotice(messageKey, ErrorTitleKey));
        }

        private void OnServerRecoveryChanged(object sender, EventArgs eventArguments)
        {
            ServerRecoveryPhase phase = ServerConnection.ServerRecoveryPhase;

            if (phase != _serverRecoveryPhase)
            {
                _serverRecoveryPhase = phase;
                ApplyServerRecoveryPhase(phase);
            }

            _viewModel.RefreshServerRecovery();
        }

        private void ApplyServerRecoveryPhase(ServerRecoveryPhase phase)
        {
            if (phase == ServerRecoveryPhase.Recovering || phase == ServerRecoveryPhase.AwaitingDecision)
            {
                DialogManager.CloseOpenDialogs();
            }

            if (phase == ServerRecoveryPhase.AwaitingDecision)
            {
                LeaveUnrecoverableScreen();
            }
            else if (phase == ServerRecoveryPhase.Recovered)
            {
                _viewModel.ShowServerRecoveryRestored();
            }
        }

        private void LeaveUnrecoverableScreen()
        {
            object currentView = Navigation.CurrentView;
            bool isSafeScreen = currentView is MainMenuScreen || currentView is GameOverScreen;

            if (!isSafeScreen)
            {
                _matchNavigation.EndMatchContext();
            }
        }

        private void OnRoomInvitationReceived(object sender, ServerEventArgs<RoomInvitation> eventArguments)
        {
            RoomInvitation roomInvitation = eventArguments?.Payload;

            if (roomInvitation == null || roomInvitation.InvitationId <= NoInvitationId)
            {
                _log.Warn("Se recibió una invitación a sala inválida.");
            }
            else if (!_isInvitationDialogOpen && CanReceiveInvitationNow())
            {
                ShowRoomInvitation(roomInvitation);
            }
        }

        private static bool CanReceiveInvitationNow()
        {
            return ServerConnection.CanReceiveRoomInvitation && !ServerConnection.IsServerRecoveryActive;
        }

        private void ShowRoomInvitation(RoomInvitation roomInvitation)
        {
            string sessionToken = ServerConnection.SessionToken;
            _isInvitationDialogOpen = true;

            try
            {
                GameDialog dialog = GameDialogFactory.CreateConfirmation(
                    RoomInvitationMessageFormatKey, RoomInvitationTitleKey);
                dialog.MessageArgument = roomInvitation.InviterNickname ?? string.Empty;
                Models.DialogResult invitationAnswer = DialogManager.ShowDialog(dialog);

                bool canAccept = invitationAnswer == Models.DialogResult.Yes && CanAcceptInSession(sessionToken);

                if (canAccept)
                {
                    if (!ServerConnection.AcceptRoomInvitation(roomInvitation.InvitationId))
                    {
                        ShowServerError(ErrorMessageHelper.UnexpectedErrorKey);
                    }
                }
            }
            finally
            {
                _isInvitationDialogOpen = false;
            }
        }

        private void OnAcceptInvitationResultReceived(
            object sender,
            ServerEventArgs<RoomInvitationAdmission> eventArguments)
        {
            RoomInvitationAdmission result = ServerConnectionManager.NormalizeOperationResult(
                eventArguments?.Payload);

            if (ServerConnection.HasSession)
            {
                if (!result.IsSuccess)
                {
                    ShowServerError(result.ErrorKey);
                }
                else if (result.RoomId <= NoRoomId)
                {
                    _log.Warn("La confirmación de invitación no identificó una sala válida.");
                    ShowServerError(ErrorMessageHelper.UnexpectedErrorKey);
                }
                else if (!ServerConnection.EnterLobby(result.RoomId))
                {
                    ShowServerError(ErrorMessageHelper.UnexpectedErrorKey);
                }
            }
        }

        private void OnEnterLobbyResultReceived(
            object sender,
            ServerEventArgs<LobbyRoomTransition> eventArguments)
        {
            LobbyRoomTransition result = ServerConnectionManager.NormalizeOperationResult(
                eventArguments?.Payload);
            LobbyRoom currentRoom = ServerConnection.CurrentRoom;

            if (ServerConnection.HasSession)
            {
                if (!result.IsSuccess)
                {
                    ShowServerError(result.ErrorKey);
                }
                else if (!IsConfirmationForCurrentRoom(result, currentRoom))
                {
                    _log.Warn("La confirmación de ingreso no coincide con la sala actual.");
                    ShowServerError(ErrorMessageHelper.UnexpectedErrorKey);
                }
                else if (!currentRoom.InGame)
                {
                    ClearHistory();
                    Navigation.NavigateToWithoutHistory(ScreenId.Lobby);
                }
            }
        }

        private static bool IsConfirmationForCurrentRoom(LobbyRoomTransition result, LobbyRoom currentRoom)
        {
            bool isCurrentRoom = result.Room != null && currentRoom != null;

            if (isCurrentRoom)
            {
                isCurrentRoom = result.Room.RoomId == currentRoom.RoomId;
            }

            return isCurrentRoom;
        }

        private void OnPlayerExpelled(object sender, ServerEventArgs<int> eventArguments)
        {
            bool hasRoomIdentifier = eventArguments != null && eventArguments.Payload > NoRoomId;

            if (hasRoomIdentifier && ServerConnection.HasSession)
            {
                _matchNavigation.EndMatchContext();
                DialogManager.ShowDialog(GameDialogFactory.CreateNotice(PlayerExpelledMessageKey, MessageTitleKey));
            }
        }

        private void OnChatErrorReceived(object sender, ServerEventArgs<string> eventArguments)
        {
            ShowServerError(eventArguments?.Payload);
        }

        private void ShowServerError(string errorKey)
        {
            if (string.IsNullOrWhiteSpace(errorKey))
            {
                _log.Warn("No se recibió una clave de error en la notificación del servidor.");
                errorKey = ErrorMessageHelper.UnexpectedErrorKey;
            }

            DialogManager.ShowDialog(GameDialogFactory.CreateNotice(errorKey, ErrorTitleKey));
        }

        private static bool CanAcceptInSession(string sessionToken)
        {
            return ServerConnection.HasSession && ServerConnection.SessionToken == sessionToken
                && ServerConnection.CanReceiveRoomInvitation;
        }
    }
}
