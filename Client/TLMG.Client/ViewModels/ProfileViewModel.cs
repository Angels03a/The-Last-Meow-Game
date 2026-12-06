using System;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;
using TLMG.Client.Validation;

namespace TLMG.Client.ViewModels
{
    public class ProfileViewModel : ViewModelBase
    {
        private const string LastPasswordChangeFormatKey = "Profile_LastPasswordChange";
        private const string ProfileDataModelErrorKey = "Profile_DataModelError";
        private const int InitialStatisticValue = 0;
        private const int MinimumRank = 1;

        private readonly INavigationManager _navigationManager;
        private readonly IProfileConnection _profileConnection;
        private bool _hasLoadedProfile;
        private bool _isEditingAvatar;
        private bool _isEditingNickname;
        private string _currentAvatarKey = AvatarCatalog.DefaultAvatarKey;
        private string _currentAvatar = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);
        private string _displayNickname;
        private string _email;
        private string _editingNickname;
        private string _lastPasswordChangeLabel;
        private int? _daysSincePasswordChange;
        private int? _totalWins;
        private int? _totalPoints;
        private int? _personalRank;
        private decimal? _winRate;

        public ProfileViewModel(INavigationManager navigationManager, IProfileConnection profileConnection)
        {
            _navigationManager = navigationManager;
            _profileConnection = profileConnection;
            NicknameError = new StatusMessage();
            BackCommand = new RelayCommand(ExecuteBack);
            ToggleAvatarEditModeCommand = new RelayCommand(ExecuteToggleAvatarEditMode);
            SelectAvatarCommand = new RelayCommand<string>(ExecuteSelectAvatar);
            BeginNicknameEditCommand = new RelayCommand(ExecuteBeginNicknameEdit);
            SaveNicknameCommand = new RelayCommand(ExecuteSaveNickname);
            ChangePasswordCommand = new RelayCommand(ExecuteChangePassword);
        }

        public ICommand BackCommand { get; }
        public ICommand ToggleAvatarEditModeCommand { get; }
        public ICommand SelectAvatarCommand { get; }
        public ICommand BeginNicknameEditCommand { get; }
        public ICommand SaveNicknameCommand { get; }
        public ICommand ChangePasswordCommand { get; }
        public bool IsGuest => _profileConnection.IsGuestSession;
        public bool IsRegisteredPlayer => !IsGuest;
        public StatusMessage NicknameError { get; }

        public bool IsEditingAvatar
        {
            get { return _isEditingAvatar; }
            private set { SetProperty(ref _isEditingAvatar, value); }
        }

        public bool IsEditingNickname
        {
            get { return _isEditingNickname; }
            private set { SetProperty(ref _isEditingNickname, value); }
        }

        public string CurrentAvatar
        {
            get { return _currentAvatar; }
            private set { SetProperty(ref _currentAvatar, value); }
        }

        public string DisplayNickname
        {
            get { return _displayNickname; }
            private set { SetProperty(ref _displayNickname, value); }
        }

        public string Email
        {
            get { return _email; }
            private set { SetProperty(ref _email, value); }
        }

        public string EditingNickname
        {
            get { return _editingNickname; }
            set { SetProperty(ref _editingNickname, value); }
        }

        public string LastPasswordChangeLabel
        {
            get { return _lastPasswordChangeLabel; }
            private set { SetProperty(ref _lastPasswordChangeLabel, value); }
        }

        public int? TotalWins
        {
            get { return _totalWins; }
            private set { SetProperty(ref _totalWins, value); }
        }

        public int? TotalPoints
        {
            get { return _totalPoints; }
            private set { SetProperty(ref _totalPoints, value); }
        }

        public int? PersonalRank
        {
            get { return _personalRank; }
            private set { SetProperty(ref _personalRank, value); }
        }

        public decimal? WinRate
        {
            get { return _winRate; }
            private set { SetProperty(ref _winRate, value); }
        }

        public void Activate()
        {
            Deactivate();
            LanguageManager.LanguageChanged += OnLanguageChanged;
            ResetProfile();

            if (IsGuest)
            {
                ShowGuestIdentity();
            }
            else
            {
                LoadProfile();
            }
        }

        public void Deactivate()
        {
            LanguageManager.LanguageChanged -= OnLanguageChanged;
        }

        protected override void OnDisposed()
        {
            Deactivate();
            NicknameError.Dispose();
            base.OnDisposed();
        }

        private void ResetProfile()
        {
            NicknameError.Hide();
            _hasLoadedProfile = false;
            IsEditingAvatar = false;
            IsEditingNickname = false;
            TotalWins = null;
            TotalPoints = null;
            PersonalRank = null;
            WinRate = null;
            _daysSincePasswordChange = null;
            UpdateLastPasswordChangeLabel();
            DisplayNickname = string.Empty;
            Email = string.Empty;
            EditingNickname = string.Empty;
            ApplyAvatar(AvatarCatalog.DefaultAvatarKey);
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            UpdateLastPasswordChangeLabel();

            if (IsGuest)
            {
                ShowGuestIdentity();
            }
        }

        private void ShowGuestIdentity()
        {
            DisplayNickname = DisplayNameHelper.Resolve(
                _profileConnection.PlayerUserId, _profileConnection.PlayerNickname);
        }

        private void UpdateLastPasswordChangeLabel()
        {
            LastPasswordChangeLabel = string.Empty;

            if (_daysSincePasswordChange.HasValue)
            {
                string passwordFormat = LanguageManager.FindText(LastPasswordChangeFormatKey);
                LastPasswordChangeLabel = string.Format(passwordFormat, _daysSincePasswordChange.Value);
            }
        }

        private void LoadProfile()
        {
            PlayerProfile profile = ServerConnectionManager.NormalizeOperationResult(
                _profileConnection.GetPlayerProfile());

            if (!profile.IsSuccess)
            {
                ShowProfileError(profile.ErrorKey);
            }
            else if (!HasValidStatistics(profile))
            {
                ShowProfileError(ProfileDataModelErrorKey);
            }
            else
            {
                ApplyProfile(profile);
            }
        }

        private void ApplyProfile(PlayerProfile profile)
        {
            DisplayNickname = profile.Nickname;
            Email = profile.Email;
            ApplyAvatar(profile.AvatarKey);
            _daysSincePasswordChange = Math.Max(InitialStatisticValue,
                (DateTime.UtcNow - profile.PasswordChangedAtUtc).Days);
            UpdateLastPasswordChangeLabel();
            ApplyStatistics(profile);
            NicknameError.Hide();
            _hasLoadedProfile = true;
        }

        private void ApplyStatistics(PlayerProfile profile)
        {
            TotalWins = profile.TotalWins;
            TotalPoints = profile.TotalPoints;
            PersonalRank = profile.PersonalRank;
            WinRate = InitialStatisticValue;

            if (profile.TotalGamesPlayed.Value > InitialStatisticValue)
            {
                WinRate = (decimal)profile.TotalWins.Value / profile.TotalGamesPlayed.Value;
            }
        }

        private static bool HasValidStatistics(PlayerProfile profile)
        {
            bool hasStatistics = profile.TotalWins.HasValue && profile.TotalPoints.HasValue
                && profile.TotalGamesPlayed.HasValue && profile.PersonalRank.HasValue;
            bool isValid = hasStatistics && HasValidTotals(profile) && profile.PersonalRank.Value >= MinimumRank;

            return isValid;
        }

        private void ExecuteBack()
        {
            _navigationManager.GoBack();
        }

        private void ExecuteToggleAvatarEditMode()
        {
            if (CanEditProfile())
            {
                IsEditingAvatar = !IsEditingAvatar;
            }
        }

        private void ExecuteSelectAvatar(string avatarKey)
        {
            if (CanEditProfile() && !string.IsNullOrEmpty(avatarKey))
            {
                if (TrySaveProfile(DisplayNickname, avatarKey))
                {
                    ApplyAvatar(avatarKey);
                    IsEditingAvatar = false;
                }
            }
        }

        private void ExecuteBeginNicknameEdit()
        {
            if (CanEditProfile())
            {
                EditingNickname = DisplayNickname;
                NicknameError.Hide();
                IsEditingNickname = true;
            }
        }

        private void ExecuteSaveNickname()
        {
            if (CanEditProfile())
            {
                string nickname = (EditingNickname ?? string.Empty).Trim();
                string validationErrorKey;
                bool isValid = InputValidator.TryValidateNickname(nickname, out validationErrorKey);

                if (!isValid)
                {
                    ShowProfileError(validationErrorKey);
                }
                else if (TrySaveProfile(nickname, _currentAvatarKey))
                {
                    DisplayNickname = nickname;
                    EditingNickname = nickname;
                    IsEditingNickname = false;
                }
            }
        }

        private void ExecuteChangePassword()
        {
            if (IsRegisteredPlayer)
            {
                _navigationManager.NavigateTo(ScreenId.ChangePassword);
            }
        }

        private bool CanEditProfile()
        {
            bool canEdit = IsRegisteredPlayer && _hasLoadedProfile;

            return canEdit;
        }

        private bool TrySaveProfile(string nickname, string avatarKey)
        {
            OperationResult result = ServerConnectionManager.NormalizeOperationResult(
                _profileConnection.UpdatePlayerProfile(nickname, avatarKey));

            if (result.IsSuccess)
            {
                NicknameError.Hide();
            }
            else
            {
                ShowProfileError(result.ErrorKey);
            }

            return result.IsSuccess;
        }

        private void ApplyAvatar(string avatarKey)
        {
            _currentAvatarKey = avatarKey;
            CurrentAvatar = AvatarCatalog.FindEmoji(avatarKey);
        }

        private void ShowProfileError(string errorKey)
        {
            if (string.IsNullOrWhiteSpace(errorKey))
            {
                errorKey = ErrorMessageHelper.UnexpectedErrorKey;
            }

            NicknameError.ShowError(LanguageManager.FindText(errorKey));
        }

        private static bool HasValidTotals(PlayerProfile profile)
        {
            return HasInitialTotals(profile) && profile.TotalGamesPlayed.Value >= profile.TotalWins.Value;
        }

        private static bool HasInitialTotals(PlayerProfile profile)
        {
            return profile.TotalWins.Value >= InitialStatisticValue
                && profile.TotalPoints.Value >= InitialStatisticValue;
        }
    }
}