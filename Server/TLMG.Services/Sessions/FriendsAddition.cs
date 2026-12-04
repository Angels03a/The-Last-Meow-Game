using TLMG.Contracts;

namespace TLMG.Services.Sessions
{
    public sealed class FriendsAddition
    {
        public FriendsAddition(
            bool isFirstOnline,
            IFriendsManagerCallback firstCallback,
            bool isSecondOnline,
            IFriendsManagerCallback secondCallback)
        {
            IsFirstOnline = isFirstOnline;
            FirstCallback = firstCallback;
            IsSecondOnline = isSecondOnline;
            SecondCallback = secondCallback;
        }

        public bool IsFirstOnline { get; }

        public IFriendsManagerCallback FirstCallback { get; }

        public bool IsSecondOnline { get; }

        public IFriendsManagerCallback SecondCallback { get; }
    }
}
