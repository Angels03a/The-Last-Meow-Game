using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Xml;
using System.Xml.Linq;

using log4net;

using TLMG.Domain.Validators;

namespace TLMG.Services.Utilities
{
    public class EmailUtility
    {
        private const string ConfigurationFileName = "EmailConfig.xml";
        private const string SenderDisplayName = "The Last Meow";
        private const int MinimumSmtpPort = 1;
        private const int NotFoundIndex = -1;
        private const string NoInnerExceptionDescription = "ninguna";
        private const string SmtpDiagnosticFormat = "Código SMTP: {0}. Tipo: {1}. Excepción interna: {2}.{3}{4}";

        private static readonly char[] _lineBreakCharacters = { '\r', '\n' };
        private static readonly ILog _log = LogManager.GetLogger(typeof(EmailUtility));

        private readonly SmtpSettings _settings;

        public EmailUtility()
        {
            string configurationPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigurationFileName);

            try
            {
                XDocument configurationDocument = XDocument.Load(configurationPath);
                _settings = ReadSettings(configurationDocument.Root);
            }
            catch (IOException ioException)
            {
                _log.Error($"No se pudo leer el archivo de configuración {ConfigurationFileName}.", ioException);
            }
            catch (UnauthorizedAccessException unauthorizedAccessException)
            {
                _log.Error($"Se denegó la lectura del archivo de configuración {ConfigurationFileName}.",
                    unauthorizedAccessException);
            }
            catch (XmlException xmlException)
            {
                _log.Error($"El archivo {ConfigurationFileName} contiene XML mal formado.", xmlException);
            }
            catch (FormatException formatException)
            {
                _log.Error($"System.Net.Mail rechazó el valor de SenderEmail en {ConfigurationFileName}.",
                    formatException);
            }
        }

        public bool SendEmail(string recipientEmail, string subject, string body)
        {
            bool isOperationSendEmailSuccessful = false;

            if (_settings == null)
            {
                _log.Error($"No se envió el correo porque {ConfigurationFileName} no tiene una configuración válida.");
            }
            else if (!IsValidMessage(recipientEmail, subject, body))
            {
                _log.Error("No se envió el correo porque el destinatario, el asunto o el cuerpo no son válidos.");
            }
            else
            {
                isOperationSendEmailSuccessful = TrySendEmail(recipientEmail, subject, body);
            }

            return isOperationSendEmailSuccessful;
        }

        internal static SmtpSettings ReadSettings(XElement rootElement)
        {
            SmtpSettings settings = null;
            string smtpServer = ReadValue(rootElement, "SmtpServer");
            string senderEmail = ReadValue(rootElement, "SenderEmail");
            string appPassword = ReadValue(rootElement, "AppPassword");
            bool hasRequiredValues = HasRequiredValues(smtpServer, senderEmail, appPassword);
            bool hasValidPort = int.TryParse(ReadValue(rootElement, "SmtpPort"), out int port)
                && IsSmtpPortInRange(port);

            if (hasRequiredValues && hasValidPort)
            {
                MailAddress sender = new MailAddress(senderEmail, SenderDisplayName);
                settings = new SmtpSettings(smtpServer, port, sender, appPassword);
            }
            else
            {
                _log.Error($"Faltan elementos obligatorios o tienen valores inválidos en {ConfigurationFileName}.");
            }

            return settings;
        }

        private static string ReadValue(XElement rootElement, string elementName)
        {
            string value = null;
            XElement element = null;

            if (rootElement != null)
            {
                element = rootElement.Element(elementName);
            }

            if (element != null)
            {
                value = element.Value;
            }

            return value;
        }

        private static bool IsValidMessage(string recipientEmail, string subject, string body)
        {
            return AccountFieldValidator.IsEmailValid(recipientEmail) && IsValidSubject(subject) && body != null;
        }

        private static bool HasRequiredValues(string smtpServer, string senderEmail, string appPassword)
        {
            bool hasServer = !string.IsNullOrWhiteSpace(smtpServer);
            bool hasPassword = !string.IsNullOrEmpty(appPassword);

            return hasServer && hasPassword && AccountFieldValidator.IsEmailValid(senderEmail);
        }

        private static bool IsSmtpPortInRange(int port)
        {
            return port >= MinimumSmtpPort && port <= IPEndPoint.MaxPort;
        }

        private static bool IsValidSubject(string subject)
        {
            bool isValidSubject = subject != null && subject.IndexOfAny(_lineBreakCharacters) == NotFoundIndex;

            return isValidSubject;
        }

        private bool TrySendEmail(string recipientEmail, string subject, string body)
        {
            bool wasSent = false;

            try
            {
                using (MailMessage mailMessage = new MailMessage(_settings.Sender, new MailAddress(recipientEmail)))
                {
                    mailMessage.Subject = subject;
                    mailMessage.Body = body;
                    mailMessage.IsBodyHtml = true;

                    using (SmtpClient smtpClient = new SmtpClient(_settings.Server, _settings.Port))
                    {
                        smtpClient.Credentials = new NetworkCredential(_settings.Sender.Address,
                            _settings.AppPassword);
                        smtpClient.EnableSsl = true;
                        smtpClient.Send(mailMessage);
                        wasSent = true;
                    }
                }
            }
            catch (FormatException formatException)
            {
                _log.Error("System.Net.Mail rechazó el formato del destinatario.", formatException);
            }
            catch (SmtpFailedRecipientException smtpFailedRecipientException)
            {
                _log.ErrorFormat("El servidor SMTP rechazó al destinatario. Envío confirmado: {0}. {1}", wasSent,
                    DescribeSmtpFailure(smtpFailedRecipientException));
            }
            catch (SmtpException smtpException)
            {
                _log.ErrorFormat("Falló la comunicación, autenticación o cierre con el servidor SMTP. "
                    + "Envío confirmado: {0}. {1}", wasSent, DescribeSmtpFailure(smtpException));
            }

            return wasSent;
        }

        internal static string DescribeSmtpFailure(SmtpException smtpException)
        {
            string innerExceptionDescription = NoInnerExceptionDescription;

            if (smtpException.InnerException != null)
            {
                innerExceptionDescription = smtpException.InnerException.GetType().FullName;
            }

            string description = string.Format(SmtpDiagnosticFormat, (int)smtpException.StatusCode,
                smtpException.GetType().FullName, innerExceptionDescription, Environment.NewLine,
                smtpException.StackTrace);

            return description;
        }

        internal sealed class SmtpSettings
        {
            internal SmtpSettings(string server, int port, MailAddress sender, string appPassword)
            {
                Server = server;
                Port = port;
                Sender = sender;
                AppPassword = appPassword;
            }

            internal string Server { get; }

            internal int Port { get; }

            internal MailAddress Sender { get; }

            internal string AppPassword { get; }
        }
    }
}
