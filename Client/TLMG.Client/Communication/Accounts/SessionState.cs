using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class SessionState : IProfileSessionContext
    {
        internal const int NoUserId = 0;
        internal const string InvalidSessionErrorKey = "Common_InvalidSessionError";

        public string SessionToken { get; private set; }

        internal bool HasSession { get { return !string.IsNullOrEmpty(SessionToken); } }

        public bool IsGuestSession { get; private set; }

        public bool HasRegisteredSession { get { return HasSession && !IsGuestSession; } }

        public int PlayerUserId { get; private set; }

        public string PlayerNickname { get; private set; }

        internal bool TryStart(SessionAuthentication logInResult, Action disconnect)
        {
            bool hasSuccess = logInResult != null && logInResult.IsSuccess;
            bool wasStarted = false;
            if (hasSuccess && disconnect != null && !string.IsNullOrWhiteSpace(logInResult.SessionToken)
                && !string.IsNullOrWhiteSpace(logInResult.Nickname) && HasValidUserId(logInResult))
            {
                disconnect();
                SessionToken = logInResult.SessionToken;
                IsGuestSession = logInResult.IsGuest;
                PlayerUserId = logInResult.UserId;
                PlayerNickname = logInResult.Nickname;
                wasStarted = true;
            }

            return wasStarted;
        }

        private static bool HasValidUserId(SessionAuthentication authentication)
        {
            return (authentication.IsGuest && authentication.UserId < NoUserId)
                || (!authentication.IsGuest && authentication.UserId > NoUserId);
        }

        internal void Reset()
        {
            SessionToken = null;
            IsGuestSession = false;
            PlayerUserId = NoUserId;
            PlayerNickname = null;
        }

        void IProfileSessionContext.UpdateNickname(string nickname)
        {
            PlayerNickname = nickname;
        }
    }
}