using System;
using System.Windows.Input;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public class LoginViewModel : ViewModelBase
    {
        private const string ScreenResourcePrefix = "Login";
        private const string IncompleteFieldsErrorKey = "Login_IncompleteFieldsError";
        private const string UnknownErrorKey = "Login_DataModelError";
        private const string SuccessMessageKey = "Login_SuccessMessage";
        private const string GuestNoSaveMessageKey = "Login_GuestNoSaveMessage";
        private const string GuestNoSaveTitleKey = "Login_GuestNoSaveTitle";
        private const string SpanishCultureCode = "es-MX";
        private const int LoginAttemptDelayMilliseconds = 50;
        private const int RedirectDelayMilliseconds = 500;

        private readonly IAccountsConnection _accountsConnection;
        private readonly INavigationManager _navigationManager;
        private readonly IDialogManager _dialogManager;
        private readonly RelayCommand _logInCommand;
        private readonly RelayCommand _playAsGuestCommand;
        private readonly RelayCommand _forgotPasswordCommand;
        private readonly RelayCommand _createAccountCommand;

        private string _email;
        private string _password;
        private bool _isEnglishActive;
        private bool _isPasswordVisible;
        private bool _isBusy;
        private DispatcherTimer _loginAttemptTimer;
        private DispatcherTimer _redirectTimer;

        public LoginViewModel(
            IAccountsConnection accountsConnection,
            INavigationManager navigationManager,
            IDialogManager dialogManager)
        {
            _accountsConnection = accountsConnection;
            _navigationManager = navigationManager;
            _dialogManager = dialogManager;

            EmailError = new StatusMessage();
            FormMessage = new StatusMessage();

            _logInCommand = new RelayCommand(ExecuteLogIn, CanExecuteLogIn);
            TogglePasswordVisibilityCommand = new RelayCommand(ExecuteTogglePasswordVisibility);
            _playAsGuestCommand = new RelayCommand(ExecutePlayAsGuest, CanExecutePlayAsGuest);
            _forgotPasswordCommand = new RelayCommand(ExecuteForgotPassword, CanExecuteForgotPassword);
            _createAccountCommand = new RelayCommand(ExecuteCreateAccount, CanExecuteCreateAccount);
            RetryRecoveryCommand = new RelayCommand(_accountsConnection.RetryMatchRecovery);
            ChangeToEnglishCommand = new RelayCommand(ExecuteChangeToEnglish);
            ChangeToSpanishCommand = new RelayCommand(ExecuteChangeToSpanish);

            UpdateActiveLanguage();
        }

        public StatusMessage EmailError { get; }

        public StatusMessage FormMessage { get; }

        public ICommand RetryRecoveryCommand { get; }

        public bool CanRetryRecovery => _accountsConnection.IsMatchRecoveryExhausted;

        public ICommand LogInCommand => _logInCommand;

        public ICommand TogglePasswordVisibilityCommand { get; }

        public ICommand PlayAsGuestCommand => _playAsGuestCommand;

        public ICommand ForgotPasswordCommand => _forgotPasswordCommand;

        public ICommand CreateAccountCommand => _createAccountCommand;

        public ICommand ChangeToEnglishCommand { get; }

        public ICommand ChangeToSpanishCommand { get; }

        public string Email
        {
            get { return _email; }
            set { SetProperty(ref _email, value); }
        }

        public string Password
        {
            get { return _password; }
            set { SetProperty(ref _password, value); }
        }

        public bool IsEnglishActive
        {
            get { return _isEnglishActive; }
            private set { SetProperty(ref _isEnglishActive, value); }
        }

        public bool IsPasswordVisible
        {
            get { return _isPasswordVisible; }
            set
            {
                bool wasChanged = SetProperty(ref _isPasswordVisible, value);
                if (wasChanged)
                {
                    OnPropertyChanged(nameof(IsPasswordHidden));
                }
            }
        }

        public bool IsPasswordHidden
        {
            get { return !_isPasswordVisible; }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                bool wasChanged = SetProperty(ref _isBusy, value);
                if (wasChanged)
                {
                    NotifyCommandsCanExecuteChanged();
                }
            }
        }

        private bool IsRecoveryActive => _accountsConnection.IsMatchRecoveryPending || CanRetryRecovery;

        public void Activate()
        {
            Deactivate();

            LanguageManager.LanguageChanged += OnLanguageChanged;
            _accountsConnection.RecoveryStateChanged += OnRecoveryStateChanged;
            UpdateActiveLanguage();
        }

        public void Deactivate()
        {
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            _accountsConnection.RecoveryStateChanged -= OnRecoveryStateChanged;
        }

        protected override void OnDisposed()
        {
            Deactivate();
            StopLoginAttemptTimer();
            StopRedirectTimer();

            EmailError.Dispose();
            FormMessage.Dispose();

            base.OnDisposed();
        }

        private void NotifyCommandsCanExecuteChanged()
        {
            _logInCommand.NotifyCanExecuteChanged();
            _playAsGuestCommand.NotifyCanExecuteChanged();
            _forgotPasswordCommand.NotifyCanExecuteChanged();
            _createAccountCommand.NotifyCanExecuteChanged();
        }

        private void ExecuteChangeToEnglish()
        {
            LanguageManager.ChangeLanguage(LanguageManager.EnglishCultureCode);
            UpdateActiveLanguage();
        }

        private void ExecuteChangeToSpanish()
        {
            LanguageManager.ChangeLanguage(SpanishCultureCode);
            UpdateActiveLanguage();
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            UpdateActiveLanguage();
            if (IsRecoveryActive)
            {
                OnRecoveryStateChanged(sender, eventArguments);
            }
        }

        private void UpdateActiveLanguage()
        {
            IsEnglishActive = LanguageManager.CurrentCulture == LanguageManager.EnglishCultureCode;
        }

        private void ExecuteLogIn()
        {
            ClearMessages();
            bool isFormValid = ValidateForm();

            if (isFormValid)
            {
                IsBusy = true;
                StartLoginAttemptTimer();
            }
        }

        private bool CanExecuteLogIn()
        {
            bool canLogIn = !IsBusy && !IsRecoveryActive;
            return canLogIn;
        }

        private void StartLoginAttemptTimer()
        {
            StopLoginAttemptTimer();
            _loginAttemptTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(LoginAttemptDelayMilliseconds)
            };
            _loginAttemptTimer.Tick += OnLoginAttemptTimerTick;
            _loginAttemptTimer.Start();
        }

        private void StopLoginAttemptTimer()
        {
            if (_loginAttemptTimer != null)
            {
                _loginAttemptTimer.Stop();
                _loginAttemptTimer.Tick -= OnLoginAttemptTimerTick;
                _loginAttemptTimer = null;
            }
        }

        private void OnLoginAttemptTimerTick(object sender, EventArgs eventArguments)
        {
            StopLoginAttemptTimer();

            SessionAuthentication logInResult = _accountsConnection.LogIn(Email, Password);

            ApplyLoginResult(logInResult);
            IsBusy = false;
        }

        private void ApplyLoginResult(SessionAuthentication logInResult)
        {
            if (logInResult.IsSuccess)
            {
                ShowSuccessAndRedirect();
            }
            else
            {
                ShowServerError(logInResult.ErrorKey);
            }
        }

        private void ShowSuccessAndRedirect()
        {
            string successText = LanguageManager.FindText(SuccessMessageKey);
            FormMessage.ShowSuccess(successText);
            if (IsRecoveryActive)
            {
                OnRecoveryStateChanged(this, EventArgs.Empty);
            }
            else
            {
                StartRedirectTimer();
            }
        }

        private void OnRecoveryStateChanged(object sender, EventArgs eventArguments)
        {
            OnPropertyChanged(nameof(CanRetryRecovery));
            NotifyCommandsCanExecuteChanged();
            if (IsRecoveryActive)
            {
                StopRedirectTimer();
                string recoveryMessageKey = "Recovery_Connecting";

                if (CanRetryRecovery)
                {
                    recoveryMessageKey = "Recovery_LocalExhausted";
                }

                FormMessage.ShowSuccess(LanguageManager.FindText(recoveryMessageKey));
            }
        }

        private void ShowServerError(string errorKey)
        {
            string effectiveKey = errorKey ?? UnknownErrorKey;
            string errorText = LanguageManager.FindText(effectiveKey);
            FormMessage.ShowError(errorText);
        }

        private void StartRedirectTimer()
        {
            StopRedirectTimer();
            _redirectTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(RedirectDelayMilliseconds)
            };
            _redirectTimer.Tick += OnRedirectTimerTick;
            _redirectTimer.Start();
        }

        private void StopRedirectTimer()
        {
            if (_redirectTimer != null)
            {
                _redirectTimer.Stop();
                _redirectTimer.Tick -= OnRedirectTimerTick;
                _redirectTimer = null;
            }
        }

        private void OnRedirectTimerTick(object sender, EventArgs eventArguments)
        {
            StopRedirectTimer();
            if (!IsRecoveryActive)
            {
                _navigationManager.NavigateToWithoutHistory(ScreenId.MainMenu);
            }
        }

        private void ExecuteTogglePasswordVisibility()
        {
            IsPasswordVisible = !IsPasswordVisible;
        }

        private void ExecutePlayAsGuest()
        {
            bool hasConfirmed = _dialogManager.Confirm(GuestNoSaveMessageKey, GuestNoSaveTitleKey);

            if (hasConfirmed)
            {
                ClearMessages();
                SessionAuthentication guestResult = _accountsConnection.StartGuestSession();

                if (guestResult.IsSuccess)
                {
                    _navigationManager.NavigateToWithoutHistory(ScreenId.MainMenu);
                }
                else
                {
                    ShowServerError(guestResult.ErrorKey);
                }
            }
        }

        private bool CanExecutePlayAsGuest()
        {
            bool canPlayAsGuest = !IsBusy && !IsRecoveryActive;
            return canPlayAsGuest;
        }

        private void ExecuteForgotPassword()
        {
            _navigationManager.NavigateTo(ScreenId.ForgotPassword);
        }

        private bool CanExecuteForgotPassword()
        {
            bool canForgotPassword = !IsBusy && !IsRecoveryActive;
            return canForgotPassword;
        }

        private void ExecuteCreateAccount()
        {
            _navigationManager.NavigateTo(ScreenId.CreateAccount);
        }

        private bool CanExecuteCreateAccount()
        {
            bool canCreateAccount = !IsBusy && !IsRecoveryActive;
            return canCreateAccount;
        }

        private bool ValidateForm()
        {
            bool hasRequiredFields = ValidateRequiredFields();
            bool isEmailValid = ValidateEmailField();
            bool isFormValid = hasRequiredFields && isEmailValid;
            return isFormValid;
        }

        private bool ValidateRequiredFields()
        {
            bool hasEmail = !string.IsNullOrWhiteSpace(Email);
            bool hasPassword = !string.IsNullOrWhiteSpace(Password);
            bool hasRequiredFields = hasEmail && hasPassword;

            if (!hasRequiredFields)
            {
                string errorText = LanguageManager.FindText(IncompleteFieldsErrorKey);
                FormMessage.ShowError(errorText);
            }

            return hasRequiredFields;
        }

        private bool ValidateEmailField()
        {
            bool isValid = ValidationHelper.TryValidateLoginEmail(
                Email, ScreenResourcePrefix, out string emailErrorKey);

            if (!isValid)
            {
                string errorText = LanguageManager.FindText(emailErrorKey);
                EmailError.ShowError(errorText);
            }

            return isValid;
        }

        private void ClearMessages()
        {
            EmailError.Hide();
            FormMessage.Hide();
        }
    }
}