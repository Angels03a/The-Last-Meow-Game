using System.Linq;
using System.Text.RegularExpressions;

namespace TLMG.Client
{
    internal static class ValidationHelper
    {
        private const int DomainIndexOffset = 1;

        private static readonly string[] _permittedEmailDomains =
        {
            "outlook.com",
            "hotmail.com",
            "live.com",
            "gmail.com",
            "uv.mx"
        };

        internal static bool TryValidateLoginEmail(string emailAddress, string screenPrefix, out string errorKey)
        {
            bool isValid = true;
            errorKey = string.Empty;

            if (!string.IsNullOrWhiteSpace(emailAddress))
            {
                bool hasForbiddenCharacters = Regex.IsMatch(emailAddress, @"[%&]");
                bool hasMissingAtOrDot = !emailAddress.Contains("@") || !emailAddress.Contains(".");

                if (hasForbiddenCharacters)
                {
                    isValid = false;
                    errorKey = $"{screenPrefix}_EmailCharactersError";
                }
                else if (hasMissingAtOrDot)
                {
                    isValid = false;
                    errorKey = $"{screenPrefix}_EmailFormatError";
                }
                else
                {
                    int atIndex = emailAddress.IndexOf('@');
                    string extractedDomain = emailAddress.Substring(atIndex + DomainIndexOffset).ToLower();

                    if (!_permittedEmailDomains.Contains(extractedDomain))
                    {
                        isValid = false;
                        errorKey = $"{screenPrefix}_EmailDomainError";
                    }
                }
            }

            return isValid;
        }
    }
}
