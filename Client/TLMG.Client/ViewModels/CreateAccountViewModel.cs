using System.Linq;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;
using TLMG.Client.Validation;

namespace TLMG.Client.ViewModels
{
    public class CreateAccountViewModel : ViewModelBase
    {
        private const string ScreenResourcePrefix = "CreateAccount";

        private const string IncompleteFieldsErrorKey = "CreateAccount_IncompleteFieldsError";
        private const string NicknameFormatErrorKey = "CreateAccount_NicknameFormatError";
        private const string NicknameOffensiveErrorKey = "CreateAccount_NicknameOffensiveError";
        private const string NicknameTakenErrorKey = "CreateAccount_NicknameTakenError";
        private const string EmailCharactersErrorKey = "CreateAccount_EmailCharactersError";
        private const string EmailFormatErrorKey = "CreateAccount_EmailFormatError";
        private const string EmailDomainErrorKey = "CreateAccount_EmailDomainError";
        private const string EmailTakenErrorKey = "CreateAccount_EmailTakenError";
        private const string PasswordPolicyErrorKey = "CreateAccount_PasswordPolicyError";
        private const string MismatchErrorKey = "CreateAccount_MismatchError";
        private const string TermsErrorKey = "CreateAccount_TermsError";
        private const string UnknownErrorKey = "CreateAccount_DataModelError";

        private const string ConfirmAbandonMessageKey = "CreateAccount_ConfirmAbandonMessage";
        private const string ConfirmAbandonTitleKey = "CreateAccount_ConfirmAbandonTitle";

        private static readonly string[] _nicknameErrorKeys =
        {
            NicknameFormatErrorKey, NicknameOffensiveErrorKey, NicknameTakenErrorKey
        };

        private static readonly string[] _emailErrorKeys =
        {
            EmailCharactersErrorKey, EmailFormatErrorKey, EmailDomainErrorKey, EmailTakenErrorKey
        };

        private readonly INavigationManager _navigation;
        private readonly IDialogManager _dialogs;
        private readonly IAccountsConnection _accountsConnection;
        private readonly RelayCommand _createAccountCommand;
        private readonly RelayCommand _backCommand;

        private string _nickname;
        private string _email;
        private string _password;
        private string _confirmPassword;
        private bool _hasAcceptedTerms;
        private bool _isBusy;

        public CreateAccountViewModel(
            INavigationManager navigation,
            IDialogManager dialogs,
            IAccountsConnection accountsConnection)
        {
            _navigation = navigation;
            _dialogs = dialogs;
            _accountsConnection = accountsConnection;

            NicknameError = new StatusMessage();
            EmailError = new StatusMessage();
            PasswordError = new StatusMessage();
            ConfirmPasswordError = new StatusMessage();
            FormMessage = new StatusMessage();

            _createAccountCommand = new RelayCommand(ExecuteCreateAccount, CanExecuteCreateAccount);
            _backCommand = new RelayCommand(ExecuteBack, CanExecuteBack);
        }

        public ICommand CreateAccountCommand => _createAccountCommand;

        public ICommand BackCommand => _backCommand;

        public StatusMessage NicknameError { get; }

        public StatusMessage EmailError { get; }

        public StatusMessage PasswordError { get; }

        public StatusMessage ConfirmPasswordError { get; }

        public StatusMessage FormMessage { get; }

        public string Nickname
        {
            get { return _nickname; }
            set { SetProperty(ref _nickname, value); }
        }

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

        public string ConfirmPassword
        {
            get { return _confirmPassword; }
            set { SetProperty(ref _confirmPassword, value); }
        }

        public bool HasAcceptedTerms
        {
            get { return _hasAcceptedTerms; }
            set { SetProperty(ref _hasAcceptedTerms, value); }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    _createAccountCommand.NotifyCanExecuteChanged();
                    _backCommand.NotifyCanExecuteChanged();
                }
            }
        }

        protected override void OnDisposed()
        {
            NicknameError.Dispose();
            EmailError.Dispose();
            PasswordError.Dispose();
            ConfirmPasswordError.Dispose();
            FormMessage.Dispose();

            base.OnDisposed();
        }

        private void ExecuteCreateAccount()
        {
            ClearErrors();
            bool isFormValid = ValidateForm();

            if (isFormValid)
            {
                IsBusy = true;

                PlayerAccountRegistration playerAccountRegistration = new PlayerAccountRegistration
                {
                    Nickname = Nickname,
                    Email = Email,
                    Password = Password,
                    HasAcceptedTerms = HasAcceptedTerms
                };

                OperationResult verificationRequestResult =
                    _accountsConnection.RequestAccountVerificationCode(
                        playerAccountRegistration,
                        LanguageManager.CurrentCulture);

                IsBusy = false;

                if (verificationRequestResult.IsSuccess)
                {
                    VerificationNavigationParameter parameter =
                        new VerificationNavigationParameter(
                            VerificationFlow.AccountRegistration,
                            playerAccountRegistration);
                    _navigation.NavigateTo(ScreenId.Verification, parameter);
                }
                else
                {
                    ApplyServerError(verificationRequestResult.ErrorKey);
                }
            }
        }

        private bool CanExecuteCreateAccount()
        {
            bool canCreateAccount = !IsBusy;
            return canCreateAccount;
        }

        private void ExecuteBack()
        {
            bool hasConfirmedAbandon = _dialogs.ConfirmWithResult(ConfirmAbandonMessageKey, ConfirmAbandonTitleKey)
                == DialogResult.Yes;

            if (hasConfirmedAbandon)
            {
                _navigation.GoBack();
            }
        }

        private bool CanExecuteBack()
        {
            bool canBack = !IsBusy;
            return canBack;
        }

        private bool ValidateForm()
        {
            bool hasNickname = !string.IsNullOrWhiteSpace(Nickname);
            bool hasEmail = !string.IsNullOrWhiteSpace(Email);
            bool hasPassword = !string.IsNullOrEmpty(Password);
            bool hasConfirmation = !string.IsNullOrEmpty(ConfirmPassword);
            bool hasRequiredFields = hasNickname && hasEmail && hasPassword && hasConfirmation;
            bool isFormValid = false;

            if (hasRequiredFields)
            {
                isFormValid = ValidateCompletedFields();
            }
            else
            {
                FormMessage.ShowError(LanguageManager.FindText(IncompleteFieldsErrorKey));
            }

            return isFormValid;
        }

        private bool ValidateCompletedFields()
        {
            bool isNicknameValid = InputValidator.TryValidateNickname(Nickname, out string nicknameErrorKey);
            bool isEmailValid = InputValidator.TryValidateEmail(Email, ScreenResourcePrefix, out string emailErrorKey);
            bool isPasswordStrong = InputValidator.MeetsPasswordPolicy(Password);
            bool hasMatchingPasswords = InputValidator.DoPasswordsMatch(Password, ConfirmPassword);

            UpdateFieldError(NicknameError, isNicknameValid, nicknameErrorKey);
            UpdateFieldError(EmailError, isEmailValid, emailErrorKey);
            UpdateFieldError(PasswordError, isPasswordStrong, PasswordPolicyErrorKey);
            UpdateFieldError(ConfirmPasswordError, hasMatchingPasswords, MismatchErrorKey);
            UpdateFieldError(FormMessage, HasAcceptedTerms, TermsErrorKey);

            bool hasValidIdentity = isNicknameValid && isEmailValid;
            bool hasValidPasswords = isPasswordStrong && hasMatchingPasswords;

            return hasValidIdentity && hasValidPasswords && HasAcceptedTerms;
        }

        private void ApplyServerError(string errorKey)
        {
            ClearErrors();
            string resolvedErrorKey = errorKey ?? UnknownErrorKey;
            StatusMessage target = FormMessage;

            if (_nicknameErrorKeys.Contains(resolvedErrorKey))
            {
                target = NicknameError;
            }
            else if (_emailErrorKeys.Contains(resolvedErrorKey))
            {
                target = EmailError;
            }
            else if (resolvedErrorKey == PasswordPolicyErrorKey)
            {
                target = PasswordError;
            }

            target.ShowError(LanguageManager.FindText(resolvedErrorKey));
        }

        private void ClearErrors()
        {
            NicknameError.Hide();
            EmailError.Hide();
            PasswordError.Hide();
            ConfirmPasswordError.Hide();
            FormMessage.Hide();
        }

        private static void UpdateFieldError(StatusMessage targetMessage, bool isValid, string errorKey)
        {
            if (isValid)
            {
                targetMessage.Hide();
            }
            else
            {
                targetMessage.ShowError(LanguageManager.FindText(errorKey));
            }
        }
    }
}