using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using log4net;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public class LobbyViewModel : ViewModelBase
    {
        private const int MaximumPlayersPerRoom = 6;
        private const int NoRoomId = 0;
        private const int NoUserId = 0;
        private const int NoSecondsRemaining = 0;
        private const int NoSelectedIndex = -1;
        private const string RoomInformationFormatKey = "Lobby_RoomInformationFormat";
        private const string GuestCannotCreateRoomErrorKey = "Lobby_GuestCannotCreateRoomError";
        private const string LeaveConfirmMessageKey = "Lobby_LeaveConfirmMessage";
        private const string LeaveConfirmTitleKey = "Lobby_LeaveConfirmTitle";
        private const string ChatEmptyErrorKey = "Lobby_ChatEmptyError";
        private const string ChatTooLongErrorKey = "Lobby_ChatTooLongError";
        private const string ChatCharactersErrorKey = "Lobby_ChatCharactersError";
        private const string UnexpectedErrorKey = "Common_UnexpectedError";

        private static readonly ILog _log = LogManager.GetLogger(typeof(LobbyViewModel));

        private static readonly int[] _cardsPerPlayerOptions =
        {
            MatchModeSettings.FourCardsPerPlayer,
            MatchModeSettings.SixCardsPerPlayer,
            MatchModeSettings.EightCardsPerPlayer
        };

        private readonly ILobbyConnection _lobbyConnection;
        private readonly INavigationManager _navigationManager;
        private readonly IDialogManager _dialogManager;
        private readonly ObservableCollection<LobbyPlayerEntry> _players;
        private readonly ObservableCollection<ChatMessageEntry> _chatMessages;
        private readonly RelayCommand _toggleReadyCommand;
        private readonly RelayCommand _sendChatCommand;

        private bool _hasRoom;
        private int _roomId;
        private string _roomInformation = string.Empty;
        private bool _isLocalPlayerReady;
        private bool _isReadyButtonEnabled;
        private int _selectedCardsPerPlayerIndex = NoSelectedIndex;
        private bool _isApplyingRoom;
        private string _chatInput = string.Empty;
        private bool _isChatEnabled;
        private bool _isGuestSession;
        private bool _isCountdownVisible;
        private int _countdownSecondsRemaining;

        public LobbyViewModel(
            ILobbyConnection lobbyConnection,
            INavigationManager navigationManager,
            IDialogManager dialogManager)
        {
            _lobbyConnection = lobbyConnection;
            _navigationManager = navigationManager;
            _dialogManager = dialogManager;
            ModerationNavigation = new RoomModerationNavigation(lobbyConnection,
                navigationManager, dialogManager, ScreenId.Lobby);

            _players = new ObservableCollection<LobbyPlayerEntry>();
            _chatMessages = new ObservableCollection<ChatMessageEntry>();

            LeaveLobbyCommand = new RelayCommand(ExecuteLeaveLobby);
            InviteFriendsCommand = new RelayCommand(ExecuteInviteFriends);
            OpenOptionsCommand = new RelayCommand(ExecuteOpenOptions);
            _toggleReadyCommand = new RelayCommand(ExecuteToggleReady, CanExecuteToggleReady);
            CancelCountdownCommand = new RelayCommand(ExecuteCancelCountdown);
            _sendChatCommand = new RelayCommand(ExecuteSendChat, CanExecuteSendChat);
            RetryChatCommand = new RelayCommand(_lobbyConnection.RetryChatConnection);
        }

        internal RoomModerationNavigation ModerationNavigation { get; }

        public ICommand LeaveLobbyCommand { get; }

        public ICommand InviteFriendsCommand { get; }

        public ICommand OpenOptionsCommand { get; }

        public ICommand ToggleReadyCommand => _toggleReadyCommand;

        public ICommand CancelCountdownCommand { get; }

        public ICommand SendChatCommand => _sendChatCommand;

        public ICommand RetryChatCommand { get; }

        public bool IsChatUnavailable => _lobbyConnection.HasRegisteredSession
            && _lobbyConnection.CurrentRoom != null && !_lobbyConnection.IsChatSubscribed;

        public ObservableCollection<LobbyPlayerEntry> Players
        {
            get { return _players; }
        }

        public ObservableCollection<ChatMessageEntry> ChatMessages
        {
            get { return _chatMessages; }
        }

        public bool HasRoom
        {
            get { return _hasRoom; }
            private set { SetProperty(ref _hasRoom, value); }
        }

        public int RoomId
        {
            get { return _roomId; }
            private set { SetProperty(ref _roomId, value); }
        }

        public int PlayerCount
        {
            get { return _players.Count; }
        }

        public int MaximumPlayers
        {
            get { return MaximumPlayersPerRoom; }
        }

        public string RoomInformation
        {
            get { return _roomInformation; }
            private set { SetProperty(ref _roomInformation, value); }
        }

        public bool IsLocalPlayerReady
        {
            get { return _isLocalPlayerReady; }
            private set { SetProperty(ref _isLocalPlayerReady, value); }
        }

        public bool IsReadyButtonEnabled
        {
            get { return _isReadyButtonEnabled; }
            private set
            {
                if (SetProperty(ref _isReadyButtonEnabled, value))
                {
                    _toggleReadyCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public int SelectedCardsPerPlayerIndex
        {
            get { return _selectedCardsPerPlayerIndex; }
            set
            {
                bool wasChanged = SetProperty(ref _selectedCardsPerPlayerIndex, value);
                if (wasChanged && !_isApplyingRoom)
                {
                    RequestCardsPerPlayerChange();
                }
            }
        }

        public string ChatInput
        {
            get { return _chatInput; }
            set { SetProperty(ref _chatInput, value); }
        }

        public bool IsChatEnabled
        {
            get { return _isChatEnabled; }
            private set
            {
                if (SetProperty(ref _isChatEnabled, value))
                {
                    _sendChatCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool IsGuestSession
        {
            get { return _isGuestSession; }
            private set { SetProperty(ref _isGuestSession, value); }
        }

        public bool IsCountdownVisible
        {
            get { return _isCountdownVisible; }
            private set { SetProperty(ref _isCountdownVisible, value); }
        }

        public int CountdownSecondsRemaining
        {
            get { return _countdownSecondsRemaining; }
            private set
            {
                if (SetProperty(ref _countdownSecondsRemaining, value))
                {
                    OnPropertyChanged(nameof(HasCountdownSeconds));
                }
            }
        }

        public bool HasCountdownSeconds
        {
            get { return _countdownSecondsRemaining > NoSecondsRemaining; }
        }

        public void Activate()
        {
            Deactivate();

            _lobbyConnection.CreateRoomResultReceived += OnCreateRoomResultReceived;
            _lobbyConnection.LobbyRoomChanged += OnLobbyRoomChanged;
            _lobbyConnection.ReadinessResultReceived += OnLobbyOperationResult<LobbyRoomTransition>;
            _lobbyConnection.MatchStartResultReceived += OnLobbyOperationResult<MatchStartAuthorization>;
            _lobbyConnection.ChangeCardsPerPlayerResultReceived += OnChangeCardsPerPlayerResultReceived;
            _lobbyConnection.ChatMessageReceived += OnChatMessageReceived;
            _lobbyConnection.ChatAvailabilityChanged += OnChatAvailabilityChanged;
            _lobbyConnection.CountdownChanged += OnCountdownChanged;
            LanguageManager.LanguageChanged += OnLanguageChanged;

            ApplyChatAvailability();
            ApplyCountdown();
            ShowOrCreateRoom();
        }

        public void Deactivate()
        {
            _lobbyConnection.CreateRoomResultReceived -= OnCreateRoomResultReceived;
            _lobbyConnection.LobbyRoomChanged -= OnLobbyRoomChanged;
            _lobbyConnection.ReadinessResultReceived -= OnLobbyOperationResult<LobbyRoomTransition>;
            _lobbyConnection.MatchStartResultReceived -= OnLobbyOperationResult<MatchStartAuthorization>;
            _lobbyConnection.ChangeCardsPerPlayerResultReceived -= OnChangeCardsPerPlayerResultReceived;
            _lobbyConnection.ChatMessageReceived -= OnChatMessageReceived;
            _lobbyConnection.ChatAvailabilityChanged -= OnChatAvailabilityChanged;
            _lobbyConnection.CountdownChanged -= OnCountdownChanged;
            LanguageManager.LanguageChanged -= OnLanguageChanged;

            _chatMessages.Clear();
        }

        protected override void OnDisposed()
        {
            Deactivate();

            base.OnDisposed();
        }

        private void ExecuteLeaveLobby()
        {
            bool hasConfirmedLeave = _dialogManager.Confirm(LeaveConfirmMessageKey, LeaveConfirmTitleKey);

            if (hasConfirmedLeave)
            {
                bool wasSent = _lobbyConnection.LeaveLobby();
                _navigationManager.ClearHistory();
                _navigationManager.NavigateToWithoutHistory(ScreenId.MainMenu);

                if (!wasSent)
                {
                    _dialogManager.ShowError(UnexpectedErrorKey);
                }
            }
        }

        private void ExecuteInviteFriends()
        {
            _navigationManager.NavigateTo(ScreenId.Friends);
        }

        private void ExecuteOpenOptions()
        {
            _navigationManager.NavigateTo(ScreenId.Options);
        }

        private void ExecuteToggleReady()
        {
            RequestReadinessChange(!IsLocalPlayerReady);
        }

        private bool CanExecuteToggleReady()
        {
            return IsReadyButtonEnabled;
        }

        private void ExecuteCancelCountdown()
        {
            RequestReadinessChange(false);
        }

        private void RequestReadinessChange(bool isReady)
        {
            if (!_lobbyConnection.ChangePlayerReadiness(isReady))
            {
                ShowCurrentRoom();
                _dialogManager.ShowError(UnexpectedErrorKey);
            }
        }

        private void ExecuteSendChat()
        {
            string messageText = ChatInputHelper.TrimMessageText(ChatInput);

            if (ChatInputHelper.IsEmptyMessage(messageText))
            {
                _dialogManager.ShowError(ChatEmptyErrorKey);
            }
            else if (messageText.Length > ChatInputHelper.MaximumMessageCharacters)
            {
                _dialogManager.ShowError(ChatTooLongErrorKey);
            }
            else if (!ChatInputHelper.CanEnterText(messageText))
            {
                _dialogManager.ShowError(ChatCharactersErrorKey);
            }
            else if (_lobbyConnection.SendChatMessage(messageText))
            {
                ChatInput = string.Empty;
            }
            else
            {
                _dialogManager.ShowError(UnexpectedErrorKey);
            }
        }

        private bool CanExecuteSendChat()
        {
            return IsChatEnabled;
        }

        private void RequestCardsPerPlayerChange()
        {
            bool isValidIndex = SelectedCardsPerPlayerIndex > NoSelectedIndex
                && SelectedCardsPerPlayerIndex < _cardsPerPlayerOptions.Length;
            LobbyRoom currentRoom = _lobbyConnection.CurrentRoom;

            if (isValidIndex && currentRoom != null)
            {
                int requestedCardsPerPlayer = _cardsPerPlayerOptions[SelectedCardsPerPlayerIndex];

                if (requestedCardsPerPlayer != currentRoom.CardsPerPlayerCount)
                {
                    bool wasSent = _lobbyConnection.ChangeCardsPerPlayer(requestedCardsPerPlayer);

                    if (!wasSent)
                    {
                        ShowCurrentRoom();
                        _dialogManager.ShowError(UnexpectedErrorKey);
                    }
                }
            }
        }

        private void ShowOrCreateRoom()
        {
            ShowCurrentRoom();
            bool needsRoom = _lobbyConnection.CurrentRoom == null && !_lobbyConnection.IsRoomCreationPending;

            if (needsRoom && !_lobbyConnection.HasRegisteredSession)
            {
                _dialogManager.ShowError(GuestCannotCreateRoomErrorKey);
                _navigationManager.GoBack();
            }
            else if (needsRoom && !_lobbyConnection.CreateRoom())
            {
                _dialogManager.ShowError(UnexpectedErrorKey);
            }
        }

        private void OnCreateRoomResultReceived(object sender, ServerEventArgs<LobbyRoomTransition> eventArgs)
        {
            LobbyRoomTransition result = ServerConnectionManager.NormalizeOperationResult(eventArgs?.Payload);

            if (result.IsSuccess && result.Room != null && _lobbyConnection.CurrentRoom != null)
            {
                ShowCurrentRoom();
            }
            else if (!result.IsSuccess)
            {
                _dialogManager.ShowError(result.ErrorKey);
            }
            else
            {
                _log.Warn("La creación de sala no devolvió una sala actual válida.");
                _dialogManager.ShowError(UnexpectedErrorKey);
            }
        }

        private void OnLobbyRoomChanged(object sender, ServerEventArgs<LobbyRoom> eventArgs)
        {
            ShowCurrentRoom();
        }

        private void OnLobbyOperationResult<ResultType>(object sender, ServerEventArgs<ResultType> eventArgs)
            where ResultType : OperationResult, new()
        {
            ResultType result = ServerConnectionManager.NormalizeOperationResult(eventArgs?.Payload);

            if (!result.IsSuccess)
            {
                _dialogManager.ShowError(result.ErrorKey);
            }
        }

        private void OnChangeCardsPerPlayerResultReceived(
            object sender,
            ServerEventArgs<LobbyRoomTransition> eventArgs)
        {
            LobbyRoomTransition result = ServerConnectionManager.NormalizeOperationResult(eventArgs?.Payload);

            if (!result.IsSuccess)
            {
                ShowCurrentRoom();
                _dialogManager.ShowError(result.ErrorKey);
            }
        }

        private void OnChatMessageReceived(object sender, ServerEventArgs<ChatMessage> eventArgs)
        {
            ChatMessage chatMessage = eventArgs?.Payload;

            if (chatMessage != null)
            {
                ChatMessageEntry newEntry = ChatEntryHelper.CreateEntry(chatMessage, _lobbyConnection.PlayerUserId);
                _chatMessages.Add(newEntry);
            }
            else
            {
                _log.Warn("Se recibió una notificación de chat sin mensaje en la sala.");
            }
        }

        private void OnChatAvailabilityChanged(object sender, EventArgs eventArgs)
        {
            OnPropertyChanged(nameof(IsChatUnavailable));
            ApplyChatAvailability();
        }

        private void OnCountdownChanged(object sender, EventArgs eventArgs)
        {
            ApplyCountdown();
        }

        private void OnLanguageChanged(object sender, EventArgs eventArgs)
        {
            ShowCurrentRoom();
        }

        private void ApplyChatAvailability()
        {
            IsChatEnabled = _lobbyConnection.IsChatSubscribed;
            IsGuestSession = !_lobbyConnection.HasRegisteredSession;
        }

        private void ApplyCountdown()
        {
            IsCountdownVisible = _lobbyConnection.IsCountdownVisible;
            CountdownSecondsRemaining = _lobbyConnection.CountdownSecondsRemaining;
        }

        private void ShowCurrentRoom()
        {
            LobbyRoom currentRoom = _lobbyConnection.CurrentRoom;

            if (currentRoom != null)
            {
                ShowRoom(currentRoom);
            }
            else
            {
                ClearRoom();
            }

            UpdateRoomInformation();
            OnPropertyChanged(nameof(PlayerCount));
            OnPropertyChanged(nameof(IsChatUnavailable));
        }

        private void ShowRoom(LobbyRoom lobbyRoom)
        {
            IReadOnlyList<LobbyPlayerEntry> playerEntries;
            bool hasValidPlayers = TryBuildPlayerEntries(lobbyRoom, out playerEntries);

            if (hasValidPlayers)
            {
                ApplyRoom(lobbyRoom, playerEntries);
            }
            else
            {
                ClearRoom();
            }
        }

        private bool TryBuildPlayerEntries(LobbyRoom room,
            out IReadOnlyList<LobbyPlayerEntry> entries)
        {
            entries = null;
            bool isValid = room != null && room.Players != null;
            List<LobbyPlayerEntry> playerEntries = new List<LobbyPlayerEntry>();

            if (isValid)
            {
                foreach (LobbyPlayer player in room.Players)
                {
                    if (player == null)
                    {
                        isValid = false;
                    }
                    else
                    {
                        playerEntries.Add(CreatePlayerEntry(room.RoomId, player));
                    }
                }
            }

            if (isValid)
            {
                entries = playerEntries.AsReadOnly();
            }
            else
            {
                _log.Warn("La instantánea de la sala contiene datos de jugadores inválidos.");
            }

            return isValid;
        }

        private LobbyPlayerEntry CreatePlayerEntry(int roomId, LobbyPlayer player)
        {
            bool isLocalPlayer = player.UserId == _lobbyConnection.PlayerUserId;
            LobbyPlayerEntry entry = new LobbyPlayerEntry
            {
                RoomId = roomId,
                UserId = player.UserId,
                Nickname = DisplayNameHelper.Resolve(player.UserId, player.Nickname),
                AvatarEmoji = AvatarCatalog.FindEmoji(player.AvatarKey),
                IsLocalPlayer = isLocalPlayer,
                IsReady = player.IsReady,
                CanReportOrBlock = _lobbyConnection.HasRegisteredSession && player.UserId > NoUserId && !isLocalPlayer
            };

            return entry;
        }

        private void ApplyRoom(LobbyRoom lobbyRoom, IReadOnlyList<LobbyPlayerEntry> playerEntries)
        {
            bool hasLocalPlayer = false;
            bool isLocalReady = false;
            _players.Clear();

            foreach (LobbyPlayerEntry playerEntry in playerEntries)
            {
                _players.Add(playerEntry);

                if (playerEntry.IsLocalPlayer)
                {
                    hasLocalPlayer = true;
                    isLocalReady = playerEntry.IsReady;
                }
            }

            RoomId = lobbyRoom.RoomId;
            HasRoom = true;
            IsLocalPlayerReady = isLocalReady;
            IsReadyButtonEnabled = hasLocalPlayer && !lobbyRoom.InGame;
            ApplyCardsPerPlayer(Array.IndexOf(_cardsPerPlayerOptions, lobbyRoom.CardsPerPlayerCount));
        }

        private void ClearRoom()
        {
            _players.Clear();
            RoomId = NoRoomId;
            HasRoom = false;
            IsLocalPlayerReady = false;
            IsReadyButtonEnabled = false;
            ApplyCardsPerPlayer(NoSelectedIndex);
        }

        private void ApplyCardsPerPlayer(int cardsPerPlayerIndex)
        {
            _isApplyingRoom = true;

            try
            {
                SelectedCardsPerPlayerIndex = cardsPerPlayerIndex;
            }
            finally
            {
                _isApplyingRoom = false;
            }
        }

        private void UpdateRoomInformation()
        {
            string roomInformation = string.Empty;

            if (HasRoom)
            {
                string roomInformationFormat = LanguageManager.FindText(RoomInformationFormatKey);
                roomInformation = string.Format(roomInformationFormat, RoomId, PlayerCount, MaximumPlayers);
            }

            RoomInformation = roomInformation;
        }
    }
}