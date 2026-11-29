namespace TLMG.Client.Communication
{
    internal interface IRegisteredSessionContext
    {
        bool HasRegisteredSession { get; }

        string SessionToken { get; }
    }
}