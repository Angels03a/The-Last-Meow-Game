using System;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using log4net;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public class MainMenuViewModel : ViewModelBase
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(MainMenuViewModel));
        private readonly IAccountsConnection _accountsConnection;
        private readonly IProfileConnection _profileConnection;
        private readonly INavigationManager _navigationManager;
        private readonly IDialogManager _dialogs;
        private string _avatarEmoji = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

        public MainMenuViewModel(IAccountsConnection accountsConnection, INavigationManager navigationManager,
            IDialogManager dialogs, IProfileConnection profileConnection)
        {
            _accountsConnection = accountsConnection;
            _profileConnection = profileConnection;
            _navigationManager = navigationManager;
            _dialogs = dialogs;

            IsGuest = _accountsConnection.IsGuestSession;
            IsRegisteredPlayer = !IsGuest;

            NavigateCommand = new RelayCommand<ScreenId>(_navigationManager.NavigateTo);
            LogOutCommand = new RelayCommand(ExecuteLogOut);
        }

        public ICommand NavigateCommand { get; }

        public ICommand LogOutCommand { get; }

        public string PlayerNickname
        {
            get
            {
                return DisplayNameHelper.Resolve(_accountsConnection.PlayerUserId,
                    _accountsConnection.PlayerNickname ?? string.Empty);
            }
        }

        public string AvatarEmoji
        {
            get { return _avatarEmoji; }
            private set { SetProperty(ref _avatarEmoji, value); }
        }

        public bool IsGuest { get; }

        public bool IsRegisteredPlayer { get; }

        public void Activate()
        {
            Deactivate();
            LanguageManager.LanguageChanged += OnLanguageChanged;
            OnPropertyChanged(nameof(PlayerNickname));
            AvatarEmoji = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

            if (IsRegisteredPlayer && _accountsConnection.IsServerRecoveryActive)
            {
                _log.Info("Se omitió la consulta del avatar del menú principal durante la recuperación general.");
            }
            else if (IsRegisteredPlayer)
            {
                PlayerProfile profileResult = _profileConnection.GetPlayerProfile();
                if (profileResult.IsSuccess)
                {
                    AvatarEmoji = AvatarCatalog.FindEmoji(profileResult.AvatarKey);
                }
                else
                {
                    _log.Warn("No se pudo obtener el avatar del jugador para el menú principal.");
                }
            }
        }

        public void Deactivate()
        {
            LanguageManager.LanguageChanged -= OnLanguageChanged;
        }

        protected override void OnDisposed()
        {
            Deactivate();
            base.OnDisposed();
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            OnPropertyChanged(nameof(PlayerNickname));
        }

        private void ExecuteLogOut()
        {
            SessionTermination logOutResult = _accountsConnection.LogOut();

            if (logOutResult.IsSuccess || _accountsConnection.PlayerUserId == SessionState.NoUserId)
            {
                _navigationManager.NavigateToWithoutHistory(ScreenId.Login);
                _navigationManager.ClearHistory();
            }
            else
            {
                _dialogs.ShowError(logOutResult.ErrorKey);
            }
        }
    }
}