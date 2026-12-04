namespace TLMG.Client.Navigation
{
    public class NewPasswordNavigationParameter
    {
        public NewPasswordNavigationParameter(string email, string verifiedCode)
        {
            Email = email;
            VerifiedCode = verifiedCode;
        }

        public string Email { get; }

        public string VerifiedCode { get; }
    }
}