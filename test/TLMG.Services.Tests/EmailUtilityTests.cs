using System.IO;
using System.Net.Mail;
using System.Xml.Linq;

using Xunit;

using TLMG.Services.Utilities;

namespace TLMG.Services.Tests
{
    public class EmailUtilityTests
    {
        private const string SmtpServer = "smtp.example.test";
        private const string SmtpPort = "587";
        private const string SenderEmail = "sender@example.test";
        private const string AppPassword = "synthetic-app-password";
        private const string SmtpServerElement = "SmtpServer";
        private const string SmtpPortElement = "SmtpPort";
        private const string SenderEmailElement = "SenderEmail";
        private const string AppPasswordElement = "AppPassword";
        private const string RecipientEmail = "player@example.test";
        private const string RejectionResponse = "5.1.1 <player@example.test> recipient rejected";

        [Fact]
        public void ReadSettings_WithCompleteConfiguration_ReturnsTheValidatedSettings()
        {
            const int ExpectedPort = 587;

            EmailUtility.SmtpSettings settings = EmailUtility.ReadSettings(CreateConfiguration());

            Assert.NotNull(settings);
            Assert.Equal(SmtpServer, settings.Server);
            Assert.Equal(ExpectedPort, settings.Port);
            Assert.NotNull(settings.Sender);
            Assert.Equal(SenderEmail, settings.Sender.Address);
            Assert.Equal(AppPassword, settings.AppPassword);
        }

        [Theory]
        [InlineData(SmtpServerElement, null)]
        [InlineData(SmtpServerElement, " ")]
        [InlineData(SmtpPortElement, null)]
        [InlineData(SmtpPortElement, "abc")]
        [InlineData(SmtpPortElement, "0")]
        [InlineData(SmtpPortElement, "65536")]
        [InlineData(SmtpPortElement, "99999999999")]
        [InlineData(SenderEmailElement, "not-an-email")]
        [InlineData(SenderEmailElement, null)]
        [InlineData(AppPasswordElement, null)]
        public void ReadSettings_WithMissingOrInvalidValue_ReturnsNoSettings(string elementName, string value)
        {
            XElement configuration = CreateConfiguration();
            configuration.SetElementValue(elementName, value);

            EmailUtility.SmtpSettings settings = EmailUtility.ReadSettings(configuration);

            Assert.Null(settings);
        }

        [Fact]
        public void ReadSettings_WithoutRootElement_ReturnsNoSettings()
        {
            Assert.Null(EmailUtility.ReadSettings(null));
        }

        [Fact]
        public void DescribeSmtpFailure_WhenTheRecipientIsRejected_KeepsTechnicalDataWithoutTheAddress()
        {
            const string NoInnerException = "ninguna";
            SmtpStatusCode statusCode = SmtpStatusCode.MailboxUnavailable;

            void RejectRecipient()
            {
                throw new SmtpFailedRecipientException(statusCode, RecipientEmail, RejectionResponse);
            }

            SmtpFailedRecipientException rejection = Assert.Throws<SmtpFailedRecipientException>(RejectRecipient);
            Assert.Contains(RecipientEmail, rejection.Message);
            Assert.NotNull(rejection.StackTrace);

            string description = EmailUtility.DescribeSmtpFailure(rejection);

            Assert.Contains(((int)statusCode).ToString(), description);
            Assert.Contains(typeof(SmtpFailedRecipientException).FullName, description);
            Assert.Contains(NoInnerException, description);
            Assert.Contains(rejection.StackTrace, description);
            Assert.DoesNotContain(RecipientEmail, description);
        }

        [Fact]
        public void DescribeSmtpFailure_WithAnInnerFailure_NamesItsTypeWithoutItsMessage()
        {
            IOException transportFailure = new IOException(RejectionResponse);

            void FailTransport()
            {
                throw new SmtpException(RejectionResponse, transportFailure);
            }

            SmtpException failure = Assert.Throws<SmtpException>(FailTransport);
            Assert.Same(transportFailure, failure.InnerException);
            Assert.NotNull(failure.StackTrace);

            string description = EmailUtility.DescribeSmtpFailure(failure);

            Assert.Contains(((int)failure.StatusCode).ToString(), description);
            Assert.Contains(typeof(SmtpException).FullName, description);
            Assert.Contains(typeof(IOException).FullName, description);
            Assert.Contains(failure.StackTrace, description);
            Assert.DoesNotContain(RecipientEmail, description);
        }

        private static XElement CreateConfiguration()
        {
            XElement configuration = new XElement("EmailConfig",
                new XElement(SmtpServerElement, SmtpServer),
                new XElement(SmtpPortElement, SmtpPort),
                new XElement(SenderEmailElement, SenderEmail),
                new XElement(AppPasswordElement, AppPassword));

            return configuration;
        }
    }
}
