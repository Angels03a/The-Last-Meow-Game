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

        internal bool TryStart(SessionAuthentication logInResult)
        {
            bool hasSuccess = logInResult != null && logInResult.IsSuccess;
            bool hasToken = hasSuccess && !string.IsNullOrEmpty(logInResult.SessionToken);

            if (hasToken)
            {
                SessionToken = logInResult.SessionToken;
                IsGuestSession = logInResult.IsGuest;
                PlayerUserId = logInResult.UserId;
                PlayerNickname = logInResult.Nickname;
            }

            return hasToken;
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