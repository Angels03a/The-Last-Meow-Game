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
    public sealed class BlockedPlayersViewModel : ViewModelBase
    {
        private const int NoUserId = 0;
        private const int EmptyCount = 0;
        private const string ModerationNotSentErrorKey = "Moderation_NotSentError";
        private static readonly ILog _log = LogManager.GetLogger(typeof(BlockedPlayersViewModel));

        private readonly IFriendsConnection _friendsConnection;
        private readonly IModerationConnection _moderationConnection;
        private readonly IDialogManager _dialogManager;
        private readonly ObservableCollection<BlockedPlayerEntry> _players;
        private bool _isActive;
        private bool _isAwaitingList;
        private bool _isBusy;
        private bool _hasLoaded;
        private bool _hasLookupFailed;

        public BlockedPlayersViewModel(IFriendsConnection friendsConnection,
            IModerationConnection moderationConnection, IDialogManager dialogManager)
        {
            _friendsConnection = friendsConnection;
            _moderationConnection = moderationConnection;
            _dialogManager = dialogManager;
            _players = new ObservableCollection<BlockedPlayerEntry>();
            Players = new ReadOnlyObservableCollection<BlockedPlayerEntry>(_players);
            RefreshCommand = new RelayCommand(Refresh);
            UnblockCommand = new RelayCommand<BlockedPlayerEntry>(Unblock);
        }

        public ReadOnlyObservableCollection<BlockedPlayerEntry> Players { get; }
        public ICommand RefreshCommand { get; }
        public ICommand UnblockCommand { get; }
        public bool CanInteract => !IsBusy;
        public bool IsEmpty => HasLoaded && Players.Count == EmptyCount;

        public bool IsBusy
        {
            get { return _isBusy; }
            private set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    OnPropertyChanged(nameof(CanInteract));
                }
            }
        }

        public bool HasLoaded
        {
            get { return _hasLoaded; }
            private set
            {
                if (SetProperty(ref _hasLoaded, value))
                {
                    OnPropertyChanged(nameof(IsEmpty));
                }
            }
        }

        public bool HasLookupFailed
        {
            get { return _hasLookupFailed; }
            private set { SetProperty(ref _hasLookupFailed, value); }
        }

        public void Activate()
        {
            if (!_isActive)
            {
                _isActive = true;
                _moderationConnection.BlockedPlayersReceived += OnBlockedPlayersReceived;
                _moderationConnection.UnblockPlayerResultReceived += OnUnblockResultReceived;

                Refresh();
            }
        }

        public void Deactivate()
        {
            _isActive = false;
            _moderationConnection.BlockedPlayersReceived -= OnBlockedPlayersReceived;
            _moderationConnection.UnblockPlayerResultReceived -= OnUnblockResultReceived;
            _isAwaitingList = false;
            IsBusy = false;
            HasLoaded = false;
            HasLookupFailed = false;
            _players.Clear();
        }

        protected override void OnDisposed()
        {
            Deactivate();
            base.OnDisposed();
        }

        private void Refresh()
        {
            if (_isActive && _friendsConnection.HasRegisteredSession && !IsBusy)
            {
                HasLoaded = false;
                HasLookupFailed = false;
                _players.Clear();
                _isAwaitingList = true;
                IsBusy = true;

                if (!_moderationConnection.GetBlockedPlayers())
                {
                    ShowFailure(ModerationNotSentErrorKey);
                }
            }
        }

        private void Unblock(BlockedPlayerEntry player)
        {
            bool canUnblock = CanUseBlockedList() && !IsBusy && IsListedPlayer(player);

            if (canUnblock)
            {
                _isAwaitingList = false;
                IsBusy = true;
                if (!_moderationConnection.UnblockPlayer(player.UserId))
                {
                    ShowFailure(ModerationNotSentErrorKey);
                }
            }
        }

        private void OnBlockedPlayersReceived(object sender, ServerEventArgs<BlockedPlayerList> eventArguments)
        {
            if (_isActive && _friendsConnection.HasRegisteredSession && IsBusy && _isAwaitingList)
            {
                BlockedPlayerList result = ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);

                if (!result.IsSuccess)
                {
                    ShowFailure(result.ErrorKey);
                }
                else if (!IsValidList(result.Players))
                {
                    _log.Warn("El servidor devolvió registros inválidos de jugadores bloqueados.");
                    ShowFailure(ErrorMessageHelper.UnexpectedErrorKey);
                }
                else
                {
                    foreach (BlockedPlayer player in result.Players)
                    {
                        _players.Add(new BlockedPlayerEntry
                        {
                            UserId = player.UserId,
                            Nickname = player.Nickname,
                            AvatarEmoji = AvatarCatalog.FindEmoji(player.AvatarKey)
                        });
                    }

                    _isAwaitingList = false;
                    HasLoaded = true;
                    IsBusy = false;
                }
            }
        }

        private void OnUnblockResultReceived(object sender, ServerEventArgs<OperationResult> eventArguments)
        {
            bool hasActiveSession = _isActive && _friendsConnection.HasRegisteredSession;

            if (hasActiveSession && IsBusy && !_isAwaitingList)
            {
                OperationResult result = ServerConnectionManager.NormalizeOperationResult(eventArguments?.Payload);

                if (result.IsSuccess)
                {
                    IsBusy = false;
                    Refresh();
                }
                else
                {
                    ShowFailure(result.ErrorKey);
                }
            }
        }

        private void ShowFailure(string errorKey)
        {
            _isAwaitingList = false;
            HasLoaded = false;
            HasLookupFailed = true;
            _players.Clear();
            IsBusy = false;

            if (string.IsNullOrWhiteSpace(errorKey))
            {
                errorKey = ErrorMessageHelper.UnexpectedErrorKey;
            }

            _dialogManager.ShowError(errorKey);
        }

        private static bool IsValidList(IEnumerable<BlockedPlayer> players)
        {
            bool isValid = players != null;
            HashSet<int> userIds = new HashSet<int>();

            if (isValid)
            {
                foreach (BlockedPlayer player in players)
                {
                    bool hasInvalidIdentity = player == null || player.UserId <= NoUserId;

                    if (hasInvalidIdentity || string.IsNullOrWhiteSpace(player.Nickname)
                        || !userIds.Add(player.UserId))
                    {
                        isValid = false;
                    }
                }
            }

            return isValid;
        }

        private bool CanUseBlockedList()
        {
            return _isActive && _friendsConnection.HasRegisteredSession && HasLoaded;
        }

        private bool IsListedPlayer(BlockedPlayerEntry player)
        {
            return IsIdentifiedPlayer(player) && _players.Contains(player);
        }

        private static bool IsIdentifiedPlayer(BlockedPlayerEntry player)
        {
            return player != null && player.UserId > NoUserId;
        }
    }
}