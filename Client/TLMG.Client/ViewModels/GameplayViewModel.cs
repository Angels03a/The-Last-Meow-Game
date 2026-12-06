using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;
using log4net;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.Presentation;
using TLMG.Client.UsersManagerReference;
using TLMG.Client.Validation;

namespace TLMG.Client.ViewModels
{
    public class GameplayViewModel : ViewModelBase
    {
        private const string NotInMatchErrorKey = "Match_NotInMatchError";
        private const string ChallengeSuccessTitleKey = "Gameplay_NoticeSuccessTitle";
        private const string ChallengeSuccessBodyKey = "Gameplay_NoticeSuccessBody";
        private const string ChallengeFailureTitleKey = "Gameplay_NoticeFailedTitle";
        private const string ChallengeFailureBodyKey = "Gameplay_NoticeFailedBody";
        private const string ChallengeSuccessIcon = "✓";
        private const string ChallengeFailureIcon = "!";
        private const int NextRoundOffset = 1;
        private const int NoBetAmount = 0;
        private const int NoUserId = 0;
        private const int NoRoomId = 0;
        private const int EmptyPileCardCount = 0;
        private const int RecoveryDisplayIntervalMilliseconds = 250;

        private static readonly ILog _log = LogManager.GetLogger(typeof(GameplayViewModel));

        private readonly RelayCommand _sendChatCommand;
        private readonly RelayCommand<HandCardEntry> _placeCardCommand;
        private readonly RelayCommand<HandCardEntry> _choosePunishmentCommand;
        private readonly RelayCommand<MatchPlayerEntry> _revealCardCommand;
        private readonly RelayCommand _placeBetCommand;
        private readonly RelayCommand _withdrawBetCommand;
        private readonly RelayCommand _increaseBetCommand;
        private readonly RelayCommand _decreaseBetCommand;
        private readonly INavigationManager _navigationManager;
        private readonly ILobbyConnection _lobbyConnection;
        private readonly RoomModerationNavigation _moderationNavigation;
        private readonly IMatchConnection _matchConnection;
        private readonly IDialogManager _dialogManager;
        private readonly MatchModeSettings _matchModeSettings;
        private readonly ObservableCollection<ChatMessageEntry> _chatMessages;

        private int _bidAmount;
        private Guid? _finishedMatchId;
        private MatchView _previousMatchView;
        private GameNotification _notification;
        private MatchBoard _board;
        private bool _isMatchUnavailable;
        private bool _isActive;
        private readonly DispatcherTimer _recoveryDisplayTimer;
        private string _recoveryMessage = string.Empty;
        private MatchPlayerEntry _selectedPlayer;
        private readonly RelayCommand<ModerationMode> _openModerationCommand;
        private string _chatInput;

        public GameplayViewModel(
            INavigationManager navigationManager,
            ILobbyConnection lobbyConnection,
            IMatchConnection matchConnection,
            IDialogManager dialogManager)
        {
            _navigationManager = navigationManager;
            _lobbyConnection = lobbyConnection;
            _matchConnection = matchConnection;
            _dialogManager = dialogManager;
            _moderationNavigation = new RoomModerationNavigation(lobbyConnection,
                navigationManager, dialogManager, ScreenId.Gameplay);
            RetryRecoveryCommand = new RelayCommand(_matchConnection.RetryMatchRecovery);
            _recoveryDisplayTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(RecoveryDisplayIntervalMilliseconds)
            };
            _recoveryDisplayTimer.Tick += UpdateRecoveryDisplay;

            int cardsPerPlayer = lobbyConnection.CurrentRoom?.CardsPerPlayerCount
                ?? MatchModeSettings.FourCardsPerPlayer;
            _matchModeSettings = MatchModeSettings.FromCardsPerPlayer(cardsPerPlayer);
            _board = MatchBoardMapper.CreateEmptyBoard();
            _chatInput = string.Empty;
            _chatMessages = new ObservableCollection<ChatMessageEntry>();

            _sendChatCommand = new RelayCommand(ExecuteSendChat, CanExecuteSendChat);
            RetryChatCommand = new RelayCommand(_lobbyConnection.RetryChatConnection);
            _placeCardCommand = new RelayCommand<HandCardEntry>(ExecutePlaceCard, CanExecutePlaceCard);
            _choosePunishmentCommand = new RelayCommand<HandCardEntry>(ExecuteChoosePunishment, CanChoosePunishment);
            _revealCardCommand = new RelayCommand<MatchPlayerEntry>(ExecuteRevealCard, CanExecuteRevealCard);
            _placeBetCommand = new RelayCommand(ExecutePlaceBet, CanExecutePlaceBet);
            _withdrawBetCommand = new RelayCommand(ExecuteWithdrawBet, CanExecuteWithdrawBet);
            _increaseBetCommand = new RelayCommand(ExecuteIncreaseBet, CanIncreaseBet);
            _decreaseBetCommand = new RelayCommand(ExecuteDecreaseBet, CanDecreaseBet);

            ExitCommand = new RelayCommand(ExecuteExit);
            _openModerationCommand = new RelayCommand<ModerationMode>(OpenModeration, CanOpenModeration);
        }

        public ICommand PlaceCardCommand => _placeCardCommand;
        public ICommand ChoosePunishmentCommand => _choosePunishmentCommand;
        public ICommand RevealCardCommand => _revealCardCommand;
        public ICommand PlaceBetCommand => _placeBetCommand;
        public ICommand WithdrawBetCommand => _withdrawBetCommand;
        public ICommand IncreaseBetCommand => _increaseBetCommand;
        public ICommand DecreaseBetCommand => _decreaseBetCommand;
        public ICommand SendChatCommand => _sendChatCommand;
        public ICommand RetryChatCommand { get; }
        public bool IsChatUnavailable => HasRegisteredRoom() && !_lobbyConnection.IsChatSubscribed;
        public ICommand ExitCommand { get; }
        public ICommand OpenModerationCommand { get { return _openModerationCommand; } }

        public GameNotification Notification
        {
            get { return _notification; }
            private set { SetProperty(ref _notification, value); }
        }
        public int CurrentRoundNumber => _board.RoundNumber;
        public string PhaseLabelKey => _board.PhaseLabelKey;
        public bool HasMatchView => _board.HasMatchView;
        public ICommand RetryRecoveryCommand { get; }
        public bool CanRetryRecovery => _matchConnection.IsMatchRecoveryExhausted;
        public string RecoveryMessage
        {
            get => _recoveryMessage;
            private set => SetProperty(ref _recoveryMessage, value);
        }
        public bool IsMatchUnavailable
        {
            get { return _isMatchUnavailable; }
            private set { SetProperty(ref _isMatchUnavailable, value); }
        }
        private bool HasCurrentMatch
        {
            get
            {
                LobbyRoom currentRoom = _lobbyConnection.CurrentRoom;
                return currentRoom != null && currentRoom.MatchId.HasValue;
            }
        }
        public bool IsCompactHand => _matchModeSettings.IsCompactHand;
        public int HandColumnCount => _matchModeSettings.HandColumnCount;
        public ObservableCollection<ChatMessageEntry> ChatMessages => _chatMessages;
        public MatchBoard Board
        {
            get { return _board; }
            private set { SetProperty(ref _board, value); }
        }

        public int BidAmount
        {
            get { return _bidAmount; }
            private set { SetProperty(ref _bidAmount, value); }
        }

        public int CurrentBidAmount => Board.CurrentBet;
        public MatchPlayerEntry SelectedPlayer
        {
            get { return _selectedPlayer; }
            set
            {
                if (SetProperty(ref _selectedPlayer, value))
                {
                    OnPropertyChanged(nameof(ContextMenuTitle));
                    _openModerationCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public string ChatInput
        {
            get { return _chatInput; }
            set
            {
                if (SetProperty(ref _chatInput, value))
                {
                    _sendChatCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public string ContextMenuTitle
        {
            get { return (SelectedPlayer?.Nickname ?? string.Empty).ToUpperInvariant(); }
        }

        public void Activate()
        {
            Deactivate();
            _isActive = true;

            _lobbyConnection.ChatMessageReceived += OnChatMessageReceived;
            _lobbyConnection.ChatAvailabilityChanged += OnChatAvailabilityChanged;
            _matchConnection.MatchViewChanged += OnMatchViewChanged;
            _matchConnection.MatchErrorReceived += OnMatchErrorReceived;
            _matchConnection.MatchAvailabilityChanged += OnMatchAvailabilityChanged;
            _matchConnection.RecoveryStateChanged += OnRecoveryStateChanged;
            _recoveryDisplayTimer.Start();
            SynchronizeBoard();
            OnChatAvailabilityChanged(this, EventArgs.Empty);
            UpdateRecoveryDisplay(this, EventArgs.Empty);

            bool hasNavigatedToGameOver = _previousMatchView != null && ShowFinishedMatch(_previousMatchView);

            if (!hasNavigatedToGameOver && _isActive)
            {
                SubscribeToMatchIfNeeded();
            }
        }

        public void Deactivate()
        {
            _isActive = false;
            _lobbyConnection.ChatMessageReceived -= OnChatMessageReceived;
            _lobbyConnection.ChatAvailabilityChanged -= OnChatAvailabilityChanged;
            _matchConnection.MatchViewChanged -= OnMatchViewChanged;
            _matchConnection.MatchErrorReceived -= OnMatchErrorReceived;
            _matchConnection.MatchAvailabilityChanged -= OnMatchAvailabilityChanged;
            _matchConnection.RecoveryStateChanged -= OnRecoveryStateChanged;
            _recoveryDisplayTimer.Stop();
            _chatMessages.Clear();
            _previousMatchView = null;
            SelectedPlayer = null;
            Notification = null;
        }

        protected override void OnDisposed()
        {
            Deactivate();
            _recoveryDisplayTimer.Tick -= UpdateRecoveryDisplay;
            base.OnDisposed();
        }

        private void SubscribeToMatchIfNeeded()
        {
            bool wasSubscriptionSent = _matchConnection.IsMatchSubscribed || _matchConnection.SubscribeToCurrentMatch();

            if (!wasSubscriptionSent && !HasCurrentMatch)
            {
                _dialogManager.ShowError(NotInMatchErrorKey);
            }
            else
            {
                HandleGameplaySendResult(wasSubscriptionSent);
            }
        }

        private void OnRecoveryStateChanged(object sender, EventArgs eventArguments)
        {
            UpdateRecoveryDisplay(sender, eventArguments);
            RefreshGameplayCommands();
        }

        private void UpdateRecoveryDisplay(object sender, EventArgs eventArguments)
        {
            string recoveryMessage = string.Empty;

            if (HasCurrentMatch)
            {
                recoveryMessage = MatchRecoveryMessageFormatter.Describe(_matchConnection);
            }

            RecoveryMessage = recoveryMessage;
            OnPropertyChanged(nameof(CanRetryRecovery));
        }

        private void ShowBoardOf(MatchView matchView)
        {
            MatchBoard nextBoard;

            if (IsCurrentMatch(matchView))
            {
                int localUserId = _lobbyConnection.PlayerUserId;
                nextBoard = MatchBoardMapper.CreateBoard(matchView, localUserId, _matchModeSettings.CardsPerPlayer);

                if (!nextBoard.HasMatchView)
                {
                    _log.WarnFormat("No se pudo representar la vista de la partida {0}.", matchView.MatchId);
                }
            }
            else
            {
                nextBoard = MatchBoardMapper.CreateEmptyBoard();
            }

            Board = nextBoard;
            IsMatchUnavailable = !_matchConnection.IsMatchSubscribed || !Board.HasMatchView;
            NotifyBoardPropertiesChanged();
            UpdateBidAmount();
            RefreshGameplayCommands();
        }

        private void SynchronizeBoard()
        {
            MatchView currentMatchView = _matchConnection.CurrentMatchView;

            if (IsCurrentMatch(currentMatchView))
            {
                _previousMatchView = currentMatchView;
            }
            else
            {
                _previousMatchView = null;
                SelectedPlayer = null;
                Notification = null;
            }

            ShowBoardOf(_previousMatchView);
        }

        private void NotifyBoardPropertiesChanged()
        {
            OnPropertyChanged(nameof(CurrentRoundNumber));
            OnPropertyChanged(nameof(PhaseLabelKey));
            OnPropertyChanged(nameof(HasMatchView));
            OnPropertyChanged(nameof(CurrentBidAmount));
        }

        private void UpdateBidAmount()
        {
            int validBidAmount = NoBetAmount;

            if (Board.CanPlaceBet && Board.MinimumBetValue <= Board.MaximumBetValue)
            {
                validBidAmount = Math.Max(Board.MinimumBetValue, Math.Min(BidAmount, Board.MaximumBetValue));
            }

            BidAmount = validBidAmount;
        }

        private void RefreshGameplayCommands()
        {
            _placeCardCommand.NotifyCanExecuteChanged();
            _choosePunishmentCommand.NotifyCanExecuteChanged();
            _revealCardCommand.NotifyCanExecuteChanged();
            RefreshBetCommands();
        }

        private void OnMatchViewChanged(object sender, ServerEventArgs<MatchView> eventArguments)
        {
            MatchView currentMatchView = eventArguments.Payload;

            if (_isActive && IsNewMatchView(currentMatchView))
            {
                UpdateChallengeNotification(currentMatchView);
                _previousMatchView = currentMatchView;
                ShowBoardOf(currentMatchView);
                UpdateRecoveryDisplay(this, EventArgs.Empty);
                ShowFinishedMatch(currentMatchView);
            }
        }

        private bool IsNewMatchView(MatchView currentMatchView)
        {
            bool isNewMatchView = IsCurrentMatch(currentMatchView) && IsNewerThanPreviousView(currentMatchView);

            return isNewMatchView;
        }

        private void UpdateChallengeNotification(MatchView currentMatchView)
        {
            if (HasChallengeFinished(currentMatchView, _previousMatchView))
            {
                string bettorNickname = FindBettorNickname(currentMatchView);
                bool wasChallengeSuccessful =
                    currentMatchView.Challenge.ChallengeStatus == MatchChallengeStatus.Succeeded;
                Notification = CreateChallengeNotification(bettorNickname, wasChallengeSuccessful);
            }
            else if (currentMatchView.Challenge?.ChallengeStatus == MatchChallengeStatus.InProgress
                || currentMatchView.MatchId != _previousMatchView?.MatchId)
            {
                Notification = null;
            }
        }

        private static string FindBettorNickname(MatchView matchView)
        {
            string bettorNickname = string.Empty;

            if (matchView.Players != null)
            {
                foreach (MatchPlayerView matchPlayer in matchView.Players)
                {
                    if (matchPlayer != null && matchPlayer.UserId == matchView.Challenge.BettorUserId)
                    {
                        bettorNickname = DisplayNameHelper.Resolve(matchPlayer.UserId, matchPlayer.Nickname);
                    }
                }
            }

            return bettorNickname;
        }

        private static GameNotification CreateChallengeNotification(string nickname, bool wasSuccessful)
        {
            GameNotification notification = new GameNotification
            {
                Subject = nickname,
                IsSuccess = wasSuccessful,
                TitleKey = ChallengeFailureTitleKey,
                BodyKey = ChallengeFailureBodyKey,
                Icon = ChallengeFailureIcon
            };

            if (wasSuccessful)
            {
                notification.TitleKey = ChallengeSuccessTitleKey;
                notification.BodyKey = ChallengeSuccessBodyKey;
                notification.Icon = ChallengeSuccessIcon;
            }

            return notification;
        }

        private static bool HasChallengeFinished(MatchView currentMatchView, MatchView previousMatchView)
        {
            bool hasChallengeFinished = false;

            if (currentMatchView?.Challenge != null && previousMatchView?.Challenge != null)
            {
                bool wasChallengeInProgress =
                    previousMatchView.Challenge.ChallengeStatus == MatchChallengeStatus.InProgress;
                bool hasFinalChallengeStatus =
                    currentMatchView.Challenge.ChallengeStatus == MatchChallengeStatus.Succeeded
                    || currentMatchView.Challenge.ChallengeStatus == MatchChallengeStatus.Failed;
                int currentRevealedCardCount =
                    MatchBoardMapper.CountRevealedCards(currentMatchView.Challenge);
                int previousRevealedCardCount =
                    MatchBoardMapper.CountRevealedCards(previousMatchView.Challenge);

                bool hasFinishedInProgressChallenge = wasChallengeInProgress && hasFinalChallengeStatus;

                hasChallengeFinished = hasFinishedInProgressChallenge
                    && IsSameChallenge(currentMatchView, previousMatchView)
                    && currentRevealedCardCount > previousRevealedCardCount;
            }

            return hasChallengeFinished;
        }

        private static bool IsSameChallenge(MatchView currentMatchView, MatchView previousMatchView)
        {
            bool isSameChallenge = currentMatchView.MatchId == previousMatchView.MatchId
                && IsSameBet(currentMatchView, previousMatchView)
                && IsSameOrNextRound(currentMatchView, previousMatchView);

            return isSameChallenge;
        }

        private bool IsCurrentMatch(MatchView matchView)
        {
            LobbyRoom currentRoom = _lobbyConnection.CurrentRoom;
            bool hasRoomAndView = matchView != null && currentRoom != null;
            bool isCurrentMatch = hasRoomAndView && HasMatchId(currentRoom, matchView);

            return isCurrentMatch;
        }

        private bool ShowFinishedMatch(MatchView matchView)
        {
            bool isFinished = matchView.Phase == MatchRoundPhase.MatchFinished
                && _finishedMatchId != matchView.MatchId;
            if (isFinished)
            {
                _finishedMatchId = matchView.MatchId;
                Notification = null;
                _navigationManager.NavigateToWithoutHistory(ScreenId.GameOver, matchView);
            }

            return isFinished;
        }

        private void OnMatchErrorReceived(object sender, ServerEventArgs<string> eventArguments)
        {
            if (_isActive && !IsRecoveringMatch())
            {
                _dialogManager.ShowError(eventArguments.Payload);
            }
        }

        private void OnMatchAvailabilityChanged(object sender, EventArgs eventArguments)
        {
            if (_isActive)
            {
                if (!_matchConnection.IsMatchSubscribed)
                {
                    Notification = null;
                }

                SynchronizeBoard();

                if (!_matchConnection.IsMatchSubscribed)
                {
                    _previousMatchView = null;
                }

                UpdateRecoveryDisplay(sender, eventArguments);
            }
        }

        private void RefreshBetCommands()
        {
            _placeBetCommand.NotifyCanExecuteChanged();
            _withdrawBetCommand.NotifyCanExecuteChanged();
            _increaseBetCommand.NotifyCanExecuteChanged();
            _decreaseBetCommand.NotifyCanExecuteChanged();
        }

        private bool IsRecoveringMatch()
        {
            bool isRecovering = _matchConnection.IsMatchRecoveryPending || _matchConnection.IsMatchRecoveryExhausted;

            return isRecovering;
        }

        private void HandleGameplaySendResult(bool wasSent)
        {
            if (!wasSent && _isActive)
            {
                RefreshGameplayCommands();
                UpdateRecoveryDisplay(this, EventArgs.Empty);

                if (!IsRecoveringMatch())
                {
                    _dialogManager.ShowError(ErrorMessageHelper.UnexpectedErrorKey);
                }
            }
        }

        private bool CanExecutePlaceBet()
        {
            bool canPlaceBet = _isActive && _matchConnection.CanSendGameplayAction && Board.CanPlaceBet
                && IsBidAmountInRange();

            return canPlaceBet;
        }

        private void ExecutePlaceBet()
        {
            if (CanExecutePlaceBet())
            {
                bool wasSent = _matchConnection.PlaceBet(BidAmount);
                HandleGameplaySendResult(wasSent);
            }
        }

        private bool CanExecuteWithdrawBet()
        {
            bool canWithdrawFromBet = _isActive && _matchConnection.CanSendGameplayAction
                && Board.CanWithdrawFromBet;

            return canWithdrawFromBet;
        }

        private void ExecuteWithdrawBet()
        {
            if (CanExecuteWithdrawBet())
            {
                bool wasSent = _matchConnection.WithdrawFromBet();
                HandleGameplaySendResult(wasSent);
            }
        }

        private bool CanIncreaseBet()
        {
            bool canIncreaseBet = CanExecutePlaceBet() && BidAmount < Board.MaximumBetValue;

            return canIncreaseBet;
        }

        private void ExecuteIncreaseBet()
        {
            if (CanIncreaseBet())
            {
                BidAmount++;
                RefreshBetCommands();
            }
        }

        private bool CanDecreaseBet()
        {
            bool canDecreaseBet = CanExecutePlaceBet() && BidAmount > Board.MinimumBetValue;

            return canDecreaseBet;
        }

        private void ExecuteDecreaseBet()
        {
            if (CanDecreaseBet())
            {
                BidAmount--;
                RefreshBetCommands();
            }
        }

        private bool CanExecuteRevealCard(MatchPlayerEntry pileOwner)
        {
            bool canRevealCard = _isActive && HasRevealablePile(pileOwner)
                && _matchConnection.CanSendGameplayAction && Board.CanRevealCard;

            return canRevealCard;
        }

        private void ExecuteRevealCard(MatchPlayerEntry pileOwner)
        {
            if (CanExecuteRevealCard(pileOwner))
            {
                bool wasSent = _matchConnection.RevealCard(pileOwner.UserId);
                HandleGameplaySendResult(wasSent);
            }
        }

        private bool CanChoosePunishment(HandCardEntry card)
        {
            bool isActiveWithCard = _isActive && card != null;
            bool canChoosePunishment = isActiveWithCard && _matchConnection.CanSendGameplayAction
                && Board.CanChoosePunishment;

            return canChoosePunishment;
        }

        private void ExecuteChoosePunishment(HandCardEntry card)
        {
            if (CanChoosePunishment(card))
            {
                bool wasSent = _matchConnection.ChoosePunishmentCard(card.Index);
                HandleGameplaySendResult(wasSent);
            }
        }

        private void ExecutePlaceCard(HandCardEntry handCard)
        {
            if (CanExecutePlaceCard(handCard))
            {
                bool wasSent = _matchConnection.PlaceCard(MatchBoardMapper.ConvertToServerCard(handCard.Kind));
                HandleGameplaySendResult(wasSent);
            }
        }

        private bool CanExecutePlaceCard(HandCardEntry handCard)
        {
            bool isActiveWithCard = _isActive && handCard != null;
            bool canPlaceCard = isActiveWithCard && Board.CanPlaceCards
                && _matchConnection.CanSendGameplayAction;

            return canPlaceCard;
        }

        private void ExecuteSendChat()
        {
            if (TryGetSendableChatMessage(out string messageText))
            {
                bool wasSent = _lobbyConnection.SendChatMessage(messageText);

                if (wasSent)
                {
                    ChatInput = string.Empty;
                }
                else if (_isActive)
                {
                    _dialogManager.ShowError(ErrorMessageHelper.UnexpectedErrorKey);
                }
            }
        }

        private bool CanExecuteSendChat()
        {
            bool canSendMessage = TryGetSendableChatMessage(out _);

            return canSendMessage;
        }

        private bool TryGetSendableChatMessage(out string messageText)
        {
            messageText = string.Empty;
            bool canSendMessage = _isActive && _lobbyConnection.IsChatSubscribed
                && InputValidator.TryValidateChatMessage(ChatInput, out messageText, out _);

            return canSendMessage;
        }

        private void OnChatAvailabilityChanged(object sender, EventArgs eventArguments)
        {
            OnPropertyChanged(nameof(IsChatUnavailable));
            _sendChatCommand.NotifyCanExecuteChanged();
        }

        private void OnChatMessageReceived(object sender, ServerEventArgs<ChatMessage> eventArguments)
        {
            ChatMessage chatMessage = eventArguments.Payload;

            if (_isActive && chatMessage != null)
            {
                ChatMessageEntry newEntry = ChatEntryHelper.CreateEntry(chatMessage, _lobbyConnection.PlayerUserId);
                _chatMessages.Add(newEntry);
            }
        }

        private void ExecuteExit()
        {
            bool wasSent = _lobbyConnection.LeaveLobby();
            _navigationManager.ClearHistory();
            _navigationManager.NavigateToWithoutHistory(ScreenId.MainMenu);

            if (!wasSent)
            {
                _dialogManager.ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private bool CanOpenModeration(ModerationMode mode)
        {
            int roomId = _lobbyConnection.CurrentRoom?.RoomId ?? NoRoomId;
            int targetUserId = SelectedPlayer?.UserId ?? NoUserId;
            bool canOpen = _moderationNavigation.CanOpen(roomId, targetUserId, mode);

            return canOpen;
        }

        private void OpenModeration(ModerationMode mode)
        {
            int roomId = _lobbyConnection.CurrentRoom?.RoomId ?? NoRoomId;
            int targetUserId = SelectedPlayer?.UserId ?? NoUserId;
            _moderationNavigation.Open(roomId, targetUserId, mode);
        }


        private bool IsNewerThanPreviousView(MatchView currentMatchView)
        {
            return _previousMatchView == null || IsDifferentMatchOrNewer(currentMatchView);
        }

        private bool IsDifferentMatchOrNewer(MatchView currentMatchView)
        {
            return _previousMatchView.MatchId != currentMatchView.MatchId
                || currentMatchView.Version > _previousMatchView.Version;
        }

        private static bool HasMatchId(LobbyRoom currentRoom, MatchView matchView)
        {
            return currentRoom.MatchId.HasValue && matchView.MatchId == currentRoom.MatchId.Value;
        }

        private bool IsBidAmountInRange()
        {
            return BidAmount >= Board.MinimumBetValue && BidAmount <= Board.MaximumBetValue;
        }

        private static bool HasRevealablePile(MatchPlayerEntry pileOwner)
        {
            return pileOwner != null && pileOwner.PileCardCount > EmptyPileCardCount;
        }

        private static bool IsSameBet(MatchView currentMatchView, MatchView previousMatchView)
        {
            return currentMatchView.Challenge.BettorUserId == previousMatchView.Challenge.BettorUserId
                && currentMatchView.Challenge.PromisedCount == previousMatchView.Challenge.PromisedCount;
        }

        private static bool IsSameOrNextRound(MatchView currentMatchView, MatchView previousMatchView)
        {
            return currentMatchView.RoundNumber >= previousMatchView.RoundNumber
                && currentMatchView.RoundNumber <= previousMatchView.RoundNumber + NextRoundOffset;
        }

        private bool HasRegisteredRoom()
        {
            return _lobbyConnection.HasRegisteredSession && _lobbyConnection.CurrentRoom != null;
        }
    }
}