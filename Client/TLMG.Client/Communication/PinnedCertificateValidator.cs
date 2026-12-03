using System;
using System.Configuration;
using System.IdentityModel.Selectors;
using System.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace TLMG.Client.Communication
{
    public sealed class PinnedCertificateValidator : X509CertificateValidator
    {
        private const string CertificateHashSettingKey = "ServerCertificateSha256";
        private const string RejectedCertificateMessage = "Unexpected or expired server certificate.";
        private const string HexadecimalSeparator = "-";

        public override void Validate(X509Certificate2 certificate)
        {
            string expectedHash = ConfigurationManager.AppSettings[CertificateHashSettingKey];
            bool isValid = false;

            if (certificate != null && !string.IsNullOrWhiteSpace(expectedHash))
            {
                DateTime nowUtc = DateTime.UtcNow;
                bool isWithinValidityPeriod = nowUtc >= certificate.NotBefore.ToUniversalTime()
                    && nowUtc <= certificate.NotAfter.ToUniversalTime();
                string receivedHash = CalculateCertificateHash(certificate);
                isValid = isWithinValidityPeriod
                    && string.Equals(receivedHash, expectedHash.Trim(), StringComparison.OrdinalIgnoreCase);
            }

            if (!isValid)
            {
                throw new SecurityTokenValidationException(RejectedCertificateMessage);
            }
        }

        private static string CalculateCertificateHash(X509Certificate2 certificate)
        {
            string certificateHash;

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(certificate.RawData);
                certificateHash = BitConverter.ToString(hash).Replace(HexadecimalSeparator, string.Empty);
            }

            return certificateHash;
        }
    }
}