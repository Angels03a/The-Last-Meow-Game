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
        private const string ConnectionLostMessageKey = "Common_ConnectionLostError";
        private const string RoomInvitationTitleKey = "Common_RoomInvitationTitle";
        private const string RoomInvitationMessageFormatKey = "Common_RoomInvitationMessageFormat";
        private const string ErrorTitleKey = "Common_ErrorTitle";
        private const string MessageTitleKey = "MainWindow_Title";
        private const string PlayerExpelledMessageKey = "Moderation_PlayerExpelledMessage";
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private const int NoRoomId = 0;
        private const int NoInvitationId = 0;
        private static readonly ILog _log = LogManager.GetLogger(typeof(MainWindow));

        private readonly MatchScreenNavigation _matchNavigation;
        private bool _isInvitationDialogOpen;

        public MainWindow(MainWindowViewModel mainWindowViewModel)
        {
            InitializeComponent();
            DataContext = mainWindowViewModel;
            _matchNavigation = new MatchScreenNavigation(ServerConnection, Navigation);
            ServerConnection.ConnectionLost += OnServerConnectionLost;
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

        public void ShowScreen(UserControl newScreen, bool saveInHistory = true)
        {
            Navigation.ShowExistingScreen(newScreen, saveInHistory);
        }

        public void GoBack()
        {
            Navigation.GoBack();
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

        private void OnServerConnectionLost(object sender, EventArgs eventArguments)
        {
            _matchNavigation.Reset();
            Navigation.NavigateToWithoutHistory(ScreenId.Login);
            Navigation.ClearHistory();
            DialogManager.ShowDialog(GameDialogFactory.CreateNotice(ConnectionLostMessageKey, ErrorTitleKey));
        }

        private void OnRoomInvitationReceived(object sender, ServerEventArgs<RoomInvitation> serverEventArguments)
        {
            RoomInvitation roomInvitation = serverEventArguments?.Payload;

            if (roomInvitation == null || roomInvitation.InvitationId <= NoInvitationId)
            {
                _log.Warn("Se recibió una invitación a sala inválida.");
            }
            else if (!_isInvitationDialogOpen && ServerConnection.CanReceiveRoomInvitation)
            {
                ShowRoomInvitation(roomInvitation);
            }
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

                bool canAccept = invitationAnswer == Models.DialogResult.Yes && ServerConnection.HasSession
                    && ServerConnection.SessionToken == sessionToken && ServerConnection.CanReceiveRoomInvitation;

                if (canAccept)
                {
                    if (!ServerConnection.AcceptRoomInvitation(roomInvitation.InvitationId))
                    {
                        ShowServerError(UnexpectedErrorKey);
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
            ServerEventArgs<RoomInvitationAdmission> serverEventArguments)
        {
            RoomInvitationAdmission result = ServerConnectionManager.NormalizeOperationResult(
                serverEventArguments?.Payload);

            if (ServerConnection.HasSession)
            {
                if (!result.IsSuccess)
                {
                    ShowServerError(result.ErrorKey);
                }
                else if (result.RoomId <= NoRoomId)
                {
                    _log.Warn("La confirmación de invitación no identificó una sala válida.");
                    ShowServerError(UnexpectedErrorKey);
                }
                else if (!ServerConnection.EnterLobby(result.RoomId))
                {
                    ShowServerError(UnexpectedErrorKey);
                }
            }
        }

        private void OnEnterLobbyResultReceived(
            object sender,
            ServerEventArgs<LobbyRoomTransition> serverEventArguments)
        {
            LobbyRoomTransition result = ServerConnectionManager.NormalizeOperationResult(
                serverEventArguments?.Payload);
            LobbyRoom currentRoom = ServerConnection.CurrentRoom;

            if (ServerConnection.HasSession)
            {
                if (!result.IsSuccess)
                {
                    ShowServerError(result.ErrorKey);
                }
                else if (result.Room == null || currentRoom == null || result.Room.RoomId != currentRoom.RoomId)
                {
                    _log.Warn("La confirmación de ingreso no coincide con la sala actual.");
                    ShowServerError(UnexpectedErrorKey);
                }
                else if (!currentRoom.InGame)
                {
                    ClearHistory();
                    Navigation.NavigateToWithoutHistory(ScreenId.Lobby);
                }
            }
        }

        private void OnPlayerExpelled(object sender, ServerEventArgs<int> eventArguments)
        {
            if (eventArguments != null && eventArguments.Payload > NoRoomId && ServerConnection.HasSession)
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
                errorKey = UnexpectedErrorKey;
            }

            DialogManager.ShowDialog(GameDialogFactory.CreateNotice(errorKey, ErrorTitleKey));
        }
    }
}