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

        public bool IsServerRecoveryActive { get { return _session.IsServerRecoveryActive; } }

        public string PlayerNickname { get { return _session.PlayerNickname; } }

        public int PlayerUserId { get { return _session.PlayerUserId; } }

        public bool IsGuestSession { get { return _session.IsGuestSession; } }

        public void RetryMatchRecovery()
        {
            _session.RetryMatchRecovery();
        }

        public SessionRecovery GetRecoveryContext()
        {
            SessionRecovery context = _session.GetRecoveryContext();

            return context;
        }

        public SessionAuthentication LogIn(string email, string password)
        {
            LogInCredentials logInRequest = new LogInCredentials
            {
                Email = email,
                Password = password
            };

            SessionAuthentication SendLogIn(UsersManagerClient client)
            {
                SessionAuthentication result = client.LogIn(logInRequest);

                return result;
            }

            SessionAuthentication logInResult = _logInSender.Send<UsersManagerClient, SessionAuthentication>(
                SendLogIn, "iniciar sesión");

            if (logInResult.IsSuccess)
            {
                logInResult = StartSessionFromLogIn(logInResult);
            }

            return logInResult;
        }

        public SessionAuthentication StartGuestSession()
        {
            SessionAuthentication SendGuestSession(SessionManagerClient client)
            {
                SessionAuthentication result = client.StartGuestSession();

                return result;
            }

            SessionAuthentication guestResult = _logInSender.Send<SessionManagerClient, SessionAuthentication>(
                SendGuestSession, "iniciar sesión como invitado");

            if (guestResult.IsSuccess)
            {
                guestResult = StartSessionFromLogIn(guestResult);
            }

            return guestResult;
        }

        public SessionTermination LogOut()
        {
            SessionTermination SendLogOut(UsersManagerClient client)
            {
                SessionTermination result = client.LogOut(_session.SessionToken);

                return result;
            }

            OperationResult CheckSession(UsersManagerClient client)
            {
                OperationResult result = client.CheckSession(_session.SessionToken);

                return result;
            }

            SessionTermination logOutResult = _logOutSender.Send<UsersManagerClient, SessionTermination>(
                SendLogOut, "cerrar sesión");

            bool isDisconnectRequired = logOutResult.IsSuccess;
            if (!logOutResult.IsSuccess && logOutResult.ErrorKey == LogOutUnconfirmedErrorKey)
            {
                OperationResult validity = _logOutSender.Send<UsersManagerClient, OperationResult>(
                    CheckSession, "comprobar el cierre de sesión");
                isDisconnectRequired = !validity.IsSuccess && validity.ErrorKey == InvalidSessionErrorKey;
            }
            else if (!logOutResult.IsSuccess)
            {
                isDisconnectRequired = logOutResult.ErrorKey == InvalidSessionErrorKey;
            }

            if (isDisconnectRequired)
            {
                _session.Disconnect();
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

        private SessionAuthentication StartSessionFromLogIn(SessionAuthentication logInResult)
        {
            SessionAuthentication sessionResult = logInResult;
            bool wasSessionStarted = _session.StartRegisteredSession(logInResult);

            if (wasSessionStarted)
            {
                logInResult.SessionToken = null;
            }
            else
            {
                sessionResult = OperationResultNormalizer.CreateFailure<SessionAuthentication>(
                    LogInConnectionErrorKey);
            }

            return sessionResult;
        }
    }
}