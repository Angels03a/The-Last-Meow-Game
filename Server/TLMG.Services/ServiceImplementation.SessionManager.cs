using TLMG.Contracts;
using TLMG.Contracts.DataContracts;

namespace TLMG.Services
{
    public partial class ServiceImplementation : ISessionManager
    {
        public SessionAuthentication StartGuestSession()
        {
            SessionAuthentication guestSessionAuthentication = ExecuteWithSystemFault(
                StartSession, "Memoria insuficiente al iniciar una sesión de invitado.");

            SessionAuthentication StartSession()
            {
                SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
                return _guestSessionService.StartGuestSession();
            }

            return guestSessionAuthentication;
        }
    }
}