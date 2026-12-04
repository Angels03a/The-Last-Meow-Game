using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Navigation
{
    public class VerificationNavigationParameter
    {
        public VerificationNavigationParameter(VerificationFlow verificationFlow)
        {
            VerificationFlow = verificationFlow;
        }

        public VerificationNavigationParameter(
            VerificationFlow verificationFlow,
            PlayerAccountRegistration pendingRegistration)
        {
            VerificationFlow = verificationFlow;
            PendingRegistration = pendingRegistration;
            if (pendingRegistration != null)
            {
                TargetEmail = pendingRegistration.Email;
            }
        }

        public VerificationNavigationParameter(VerificationFlow verificationFlow, string targetEmail)
        {
            VerificationFlow = verificationFlow;
            TargetEmail = targetEmail;
        }

        public VerificationFlow VerificationFlow { get; }

        public PlayerAccountRegistration PendingRegistration { get; }

        public string TargetEmail { get; }

        public string VerifiedCode { get; set; }
    }
}