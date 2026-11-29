namespace TLMG.Client.Communication
{
    internal interface IProfileSessionContext : IRegisteredSessionContext
    {
        bool IsGuestSession { get; }

        int PlayerUserId { get; }

        string PlayerNickname { get; }

        void UpdateNickname(string nickname);
    }
}