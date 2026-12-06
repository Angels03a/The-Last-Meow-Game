using System;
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
    public class FriendsViewModel : ViewModelBase
    {
        private const string InvitationSentMessageKey = "Friends_InvitationSentMessage";
        private const string RequestSentMessageKey = "Friends_RequestSentMessage";
        private const string RequestDeclinedMessageKey = "Friends_RequestDeclinedMessage";
        private const string RequestAcceptedFormatKey = "Friends_RequestAcceptedFormat";
        private const string NewRequestFormatKey = "Friends_NewRequestFormat";
        private const int EmptyCount = 0;

        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendsViewModel));
        private readonly IFriendsConnection _friendsConnection;
        private readonly INavigationManager _navigationManager;
        private readonly RelayCommand _addFriendCommand;
        private readonly RelayCommand<FriendRequestEntry> _acceptRequestCommand;
        private readonly RelayCommand<FriendRequestEntry> _declineRequestCommand;

        private string _newFriendNickname = string.Empty;
        private string _friendsBadgeCount = string.Empty;
        private string _pendingBadgeCount = string.Empty;
        private bool _isRegisteredPlayer;
        private bool _isEmptyFriendsVisible;
        private bool _isEmptyPendingVisible;
        private bool _isBusy;

        public FriendsViewModel(IFriendsConnection friendsConnection, INavigationManager navigationManager,
            BlockedPlayersViewModel blockedPlayers)
        {
            _friendsConnection = friendsConnection;
            _navigationManager = navigationManager;
            BlockedPlayers = blockedPlayers;
            FriendsList = new ObservableCollection<FriendEntry>();
            PendingRequests = new ObservableCollection<FriendRequestEntry>();
            FriendsMessage = new StatusMessage();
            BackCommand = new RelayCommand(ExecuteBack);
            InviteFriendCommand = new RelayCommand<FriendEntry>(ExecuteInviteFriend, CanExecuteInviteFriend);
            _addFriendCommand = new RelayCommand(ExecuteAddFriend, CanExecuteAddFriend);
            _acceptRequestCommand = new RelayCommand<FriendRequestEntry>(ExecuteAcceptRequest, CanExecuteAnswerRequest);
            _declineRequestCommand = new RelayCommand<FriendRequestEntry>(
                ExecuteDeclineRequest, CanExecuteAnswerRequest);
            RefreshLists();
        }

        public ICommand BackCommand { get; }
        public ICommand InviteFriendCommand { get; }
        public ICommand AddFriendCommand => _addFriendCommand;
        public ICommand AcceptRequestCommand => _acceptRequestCommand;
        public ICommand DeclineRequestCommand => _declineRequestCommand;
        public ObservableCollection<FriendEntry> FriendsList { get; }
        public ObservableCollection<FriendRequestEntry> PendingRequests { get; }
        public StatusMessage FriendsMessage { get; }
        public BlockedPlayersViewModel BlockedPlayers { get; }

        public string NewFriendNickname
        {
            get { return _newFriendNickname; }
            set
            {
                if (SetProperty(ref _newFriendNickname, value))
                {
                    _addFriendCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public string FriendsBadgeCount
        {
            get { return _friendsBadgeCount; }
            private set { SetProperty(ref _friendsBadgeCount, value); }
        }

        public string PendingBadgeCount
        {
            get { return _pendingBadgeCount; }
            private set { SetProperty(ref _pendingBadgeCount, value); }
        }

        public bool IsRegisteredPlayer
        {
            get { return _isRegisteredPlayer; }
            private set
            {
                if (SetProperty(ref _isRegisteredPlayer, value))
                {
                    OnPropertyChanged(nameof(IsGuest));
                    _addFriendCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public bool IsGuest => !IsRegisteredPlayer;

        public bool IsEmptyFriendsVisible
        {
            get { return _isEmptyFriendsVisible; }
            private set { SetProperty(ref _isEmptyFriendsVisible, value); }
        }

        public bool IsEmptyPendingVisible
        {
            get { return _isEmptyPendingVisible; }
            private set { SetProperty(ref _isEmptyPendingVisible, value); }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
            private set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    NotifyRequestCommandsCanExecuteChanged();
                }
            }
        }

        public void Activate()
        {
            Deactivate();
            _friendsConnection.FriendListReceived += OnFriendListReceived;
            _friendsConnection.FriendPresenceChanged += OnFriendPresenceChanged;
            _friendsConnection.FriendRequestReceived += OnFriendRequestReceived;
            _friendsConnection.FriendAdded += OnFriendAdded;
            _friendsConnection.InviteFriendResultReceived += OnInviteFriendResultReceived;
            _friendsConnection.SendFriendRequestResultReceived += OnSendFriendRequestResultReceived;
            _friendsConnection.AcceptFriendRequestResultReceived += OnAcceptFriendRequestResultReceived;
            _friendsConnection.DeclineFriendRequestResultReceived += OnDeclineFriendRequestResultReceived;
            LanguageManager.LanguageChanged += OnLanguageChanged;
            BlockedPlayers.Activate();
            RefreshLists();

            if (_friendsConnection.HasSession && !_friendsConnection.RequestFriendList())
            {
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        public void Deactivate()
        {
            _friendsConnection.FriendListReceived -= OnFriendListReceived;
            _friendsConnection.FriendPresenceChanged -= OnFriendPresenceChanged;
            _friendsConnection.FriendRequestReceived -= OnFriendRequestReceived;
            _friendsConnection.FriendAdded -= OnFriendAdded;
            _friendsConnection.InviteFriendResultReceived -= OnInviteFriendResultReceived;
            _friendsConnection.SendFriendRequestResultReceived -= OnSendFriendRequestResultReceived;
            _friendsConnection.AcceptFriendRequestResultReceived -= OnAcceptFriendRequestResultReceived;
            _friendsConnection.DeclineFriendRequestResultReceived -= OnDeclineFriendRequestResultReceived;
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            BlockedPlayers.Deactivate();
            IsBusy = false;
        }

        protected override void OnDisposed()
        {
            Deactivate();
            FriendsMessage.Dispose();
            BlockedPlayers.Dispose();
            base.OnDisposed();
        }

        private void ExecuteBack()
        {
            _navigationManager.GoBack();
        }

        private void ExecuteInviteFriend(FriendEntry friendEntry)
        {
            if (!CanExecuteInviteFriend(friendEntry)
                || !_friendsConnection.InviteFriendToRoom(friendEntry.UserId))
            {
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private bool CanExecuteInviteFriend(FriendEntry friendEntry)
        {
            bool hasRoomSession = _friendsConnection.HasSession && _friendsConnection.HasCurrentRoom;
            bool canInvite = hasRoomSession && friendEntry != null && friendEntry.CanBeInvited;

            return canInvite;
        }

        private void ExecuteAddFriend()
        {
            if (CanExecuteAddFriend())
            {
                SendRequest(NewFriendNickname.Trim(), _friendsConnection.SendFriendRequest);
            }
        }

        private bool CanExecuteAddFriend()
        {
            bool canAdd = IsRegisteredPlayer && _friendsConnection.HasRegisteredSession && HasNicknameToAdd();

            return canAdd;
        }

        private void ExecuteAcceptRequest(FriendRequestEntry requestEntry)
        {
            if (CanExecuteAnswerRequest(requestEntry))
            {
                SendRequest(requestEntry.FriendRequestId, _friendsConnection.AcceptFriendRequest);
            }
        }

        private void ExecuteDeclineRequest(FriendRequestEntry requestEntry)
        {
            if (CanExecuteAnswerRequest(requestEntry))
            {
                SendRequest(requestEntry.FriendRequestId, _friendsConnection.DeclineFriendRequest);
            }
        }

        private void SendRequest<RequestType>(RequestType request, Func<RequestType, bool> send)
        {
            FriendsMessage.Hide();
            IsBusy = true;

            if (!send(request))
            {
                IsBusy = false;
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private bool CanExecuteAnswerRequest(FriendRequestEntry requestEntry)
        {
            bool canAnswer = _friendsConnection.HasSession && IsIncomingRequest(requestEntry) && !IsBusy;

            return canAnswer;
        }

        private void NotifyRequestCommandsCanExecuteChanged()
        {
            _addFriendCommand.NotifyCanExecuteChanged();
            _acceptRequestCommand.NotifyCanExecuteChanged();
            _declineRequestCommand.NotifyCanExecuteChanged();
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            RefreshLists();
        }

        private void OnFriendListReceived(object sender, ServerEventArgs<FriendsSubscriptionSnapshot> eventArguments)
        {
            FriendsSubscriptionSnapshot result =
                ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);

            if (result.IsSuccess)
            {
                RefreshLists();
            }
            else
            {
                ShowError(result.ErrorKey);
            }
        }

        private void OnFriendPresenceChanged(object sender, ServerEventArgs<Friend> eventArguments)
        {
            RefreshLists();
        }

        private void OnFriendRequestReceived(object sender, ServerEventArgs<FriendRequest> eventArguments)
        {
            FriendRequest request = eventArguments?.Payload;

            if (request != null)
            {
                RefreshLists();
                ShowSuccessWithNickname(NewRequestFormatKey, request.UserId, request.Nickname);
            }
            else
            {
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private void OnFriendAdded(object sender, ServerEventArgs<Friend> eventArguments)
        {
            Friend friend = eventArguments?.Payload;

            if (friend != null)
            {
                RefreshLists();
                ShowAcceptedFriend(friend);
            }
            else
            {
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private void OnInviteFriendResultReceived(object sender, ServerEventArgs<OperationResult> eventArguments)
        {
            OperationResult result = ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);
            ShowResult(result, InvitationSentMessageKey);
        }

        private void OnSendFriendRequestResultReceived(
            object sender, ServerEventArgs<FriendRequestConfirmation> eventArguments)
        {
            FriendRequestConfirmation result =
                ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);
            CompleteRequest();

            if (!result.IsSuccess)
            {
                ShowError(result.ErrorKey);
            }
            else if (result.NewFriend != null)
            {
                NewFriendNickname = string.Empty;
                ShowAcceptedFriend(result.NewFriend);
            }
            else if (result.SentFriendRequest != null)
            {
                NewFriendNickname = string.Empty;
                FriendsMessage.ShowSuccess(LanguageManager.FindText(RequestSentMessageKey));
            }
            else
            {
                _log.Warn("La respuesta de amistad exitosa no contiene un amigo ni una solicitud pendiente.");
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private void OnAcceptFriendRequestResultReceived(
            object sender, ServerEventArgs<FriendshipAcceptance> eventArguments)
        {
            FriendshipAcceptance result = ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);
            CompleteRequest();

            if (result.IsSuccess)
            {
                ShowAcceptedFriend(result.NewFriend);
            }
            else
            {
                ShowError(result.ErrorKey);
            }
        }

        private void OnDeclineFriendRequestResultReceived(
            object sender, ServerEventArgs<FriendshipDecline> eventArguments)
        {
            FriendshipDecline result = ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);
            CompleteRequest();
            ShowResult(result, RequestDeclinedMessageKey);
        }

        private void CompleteRequest()
        {
            IsBusy = false;
            RefreshLists();
        }

        private void RefreshLists()
        {
            bool hasSession = _friendsConnection.HasSession;
            bool hasFriendsSnapshot = FriendsListProjection.PopulateFriends(_friendsConnection, FriendsList);
            bool hasPendingSnapshot = FriendsListProjection.PopulatePending(_friendsConnection, PendingRequests);
            IsRegisteredPlayer = _friendsConnection.HasRegisteredSession;
            FriendsBadgeCount = string.Empty;
            PendingBadgeCount = string.Empty;

            if (hasFriendsSnapshot)
            {
                FriendsBadgeCount = FriendsList.Count.ToString();
            }

            if (hasPendingSnapshot)
            {
                PendingBadgeCount = PendingRequests.Count.ToString();
            }

            IsEmptyFriendsVisible = hasSession && hasFriendsSnapshot && FriendsList.Count == EmptyCount;
            IsEmptyPendingVisible = hasSession && hasPendingSnapshot && PendingRequests.Count == EmptyCount;
            NotifyRequestCommandsCanExecuteChanged();
        }

        private void ShowAcceptedFriend(Friend friend)
        {
            if (friend != null)
            {
                ShowSuccessWithNickname(RequestAcceptedFormatKey, friend.UserId, friend.Nickname);
            }
            else
            {
                _log.Warn("La aceptación de amistad exitosa no contiene el nuevo amigo.");
                ShowError(ErrorMessageHelper.UnexpectedErrorKey);
            }
        }

        private void ShowResult(OperationResult result, string successMessageKey)
        {
            if (result.IsSuccess)
            {
                FriendsMessage.ShowSuccess(LanguageManager.FindText(successMessageKey));
            }
            else
            {
                ShowError(result.ErrorKey);
            }
        }

        private void ShowError(string errorKey)
        {
            if (string.IsNullOrWhiteSpace(errorKey))
            {
                errorKey = ErrorMessageHelper.UnexpectedErrorKey;
            }

            FriendsMessage.ShowError(LanguageManager.FindText(errorKey));
        }

        private void ShowSuccessWithNickname(string formatKey, int userId, string nickname)
        {
            string messageFormat = LanguageManager.FindText(formatKey);
            string displayName = DisplayNameHelper.Resolve(userId, nickname);
            FriendsMessage.ShowSuccess(string.Format(messageFormat, displayName));
        }

        private bool HasNicknameToAdd()
        {
            return !string.IsNullOrWhiteSpace(NewFriendNickname) && !IsBusy;
        }

        private static bool IsIncomingRequest(FriendRequestEntry requestEntry)
        {
            return requestEntry != null && requestEntry.IsIncoming;
        }
    }
}