using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class AccountsConnection : IAccountsConnection
    {
        private const string LogInConnectionErrorKey = "Login_NetworkError";
        private const string LogInUnexpectedErrorKey = "Login_DataModelError";
        private const string RegistrationConnectionErrorKey = "CreateAccount_NetworkError";
        private const string RegistrationUnexpectedErrorKey = "CreateAccount_DataModelError";
        private const string LogOutUnconfirmedErrorKey = "MainMenu_LogOutUnconfirmed";
        private const string InvalidSessionErrorKey = "Common_InvalidSessionError";

        private readonly IAccountSessionContext _session;
        private readonly RequestSender _logInSender = new RequestSender(
            LogInConnectionErrorKey, LogInUnexpectedErrorKey);
        private readonly RequestSender _registrationSender = new RequestSender(
            RegistrationConnectionErrorKey, RegistrationUnexpectedErrorKey);
        private readonly RequestSender _logOutSender = new RequestSender(
            LogOutUnconfirmedErrorKey, LogOutUnconfirmedErrorKey);

        internal AccountsConnection(IAccountSessionContext session)
        {
            _session = session;
        }

        public event EventHandler RecoveryStateChanged
        {
            add { _session.RecoveryStateChanged += value; }
            remove { _session.RecoveryStateChanged -= value; }
        }

        public bool IsMatchRecoveryPending { get { return _session.IsMatchRecoveryPending; } }

        public bool IsMatchRecoveryExhausted { get { return _session.IsMatchRecoveryExhausted; } }

        public string PlayerNickname { get { return _session.PlayerNickname; } }

        public int PlayerUserId { get { return _session.PlayerUserId; } }

        public bool IsGuestSession { get { return _session.IsGuestSession; } }

        public void RetryMatchRecovery()
        {
            _session.RetryMatchRecovery();
        }

        public OperationRecoveryContextResult GetRecoveryContext()
        {
            OperationRecoveryContextResult context = _session.GetRecoveryContext();

            return context;
        }

        public OperationLogInResult LogIn(string email, string password)
        {
            OperationLogInRequest logInRequest = new OperationLogInRequest
            {
                Email = email,
                Password = password
            };

            OperationLogInResult SendLogIn(UsersManagerClient client)
            {
                OperationLogInResult result = client.LogIn(logInRequest);

                return result;
            }

            OperationLogInResult logInResult = _logInSender.Send<UsersManagerClient, OperationLogInResult>(
                SendLogIn, "iniciar sesión");

            if (logInResult.IsSuccess)
            {
                logInResult = StartSessionFromLogIn(logInResult);
            }

            return logInResult;
        }

        public OperationLogInResult StartGuestSession()
        {
            OperationLogInResult SendGuestSession(SessionManagerClient client)
            {
                OperationLogInResult result = client.StartGuestSession();

                return result;
            }

            OperationLogInResult guestResult = _logInSender.Send<SessionManagerClient, OperationLogInResult>(
                SendGuestSession, "iniciar sesión como invitado");

            if (guestResult.IsSuccess)
            {
                guestResult = StartSessionFromLogIn(guestResult);
            }

            return guestResult;
        }

        public LogOutResult LogOut()
        {
            LogOutResult SendLogOut(UsersManagerClient client)
            {
                LogOutResult result = client.LogOut(_session.SessionToken);

                return result;
            }

            OperationResult CheckSession(UsersManagerClient client)
            {
                OperationResult result = client.CheckSession(_session.SessionToken);

                return result;
            }

            LogOutResult logOutResult = _logOutSender.Send<UsersManagerClient, LogOutResult>(
                SendLogOut, "cerrar sesión");

            if (!logOutResult.IsSuccess && logOutResult.ErrorKey == LogOutUnconfirmedErrorKey)
            {
                OperationResult validity = _logOutSender.Send<UsersManagerClient, OperationResult>(
                    CheckSession, "comprobar el cierre de sesión");
                if (!validity.IsSuccess && validity.ErrorKey == InvalidSessionErrorKey)
                {
                    logOutResult = new LogOutResult { IsSuccess = true, ErrorKey = string.Empty };
                }
            }

            if (logOutResult.IsSuccess || logOutResult.ErrorKey == InvalidSessionErrorKey)
            {
                _session.Disconnect();
                logOutResult = new LogOutResult { IsSuccess = true, ErrorKey = string.Empty };
            }

            return logOutResult;
        }

        public OperationResult RequestAccountVerificationCode(
            PlayerAccountRegistration playerAccountRegistration, string cultureCode)
        {
            OperationResult SendVerificationCode(UsersManagerClient client)
            {
                OperationResult result = client.RequestAccountVerificationCode(
                    playerAccountRegistration, cultureCode);

                return result;
            }

            OperationResult verificationResult = _registrationSender.Send<UsersManagerClient, OperationResult>(
                SendVerificationCode, "solicitar el código de verificación");

            return verificationResult;
        }

        public OperationResult CompletePlayerAccountRegistration(
            PlayerAccountRegistration playerAccountRegistration, string verificationCode)
        {
            OperationResult CompleteRegistration(UsersManagerClient client)
            {
                OperationResult result = client.CompletePlayerAccountRegistration(
                    playerAccountRegistration, verificationCode);

                return result;
            }

            OperationResult registrationResult = _registrationSender.Send<UsersManagerClient, OperationResult>(
                CompleteRegistration, "completar el registro de la cuenta");

            return registrationResult;
        }

        public OperationResult ResendAccountVerificationCode(string email, string cultureCode)
        {
            OperationResult ResendVerificationCode(UsersManagerClient client)
            {
                OperationResult result = client.ResendAccountVerificationCode(email, cultureCode);

                return result;
            }

            OperationResult verificationResult = _registrationSender.Send<UsersManagerClient, OperationResult>(
                ResendVerificationCode, "reenviar el código de verificación");

            return verificationResult;
        }

        private OperationLogInResult StartSessionFromLogIn(OperationLogInResult logInResult)
        {
            OperationLogInResult sessionResult = logInResult;
            bool wasSessionStarted = _session.StartRegisteredSession(logInResult);

            if (wasSessionStarted)
            {
                logInResult.SessionToken = null;
            }
            else
            {
                sessionResult = OperationResultNormalizer.CreateFailure<OperationLogInResult>(
                    LogInConnectionErrorKey);
            }

            return sessionResult;
        }
    }
}