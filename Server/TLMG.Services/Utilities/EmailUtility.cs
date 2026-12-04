using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Xml;
using System.Xml.Linq;

using log4net;

namespace TLMG.Services.Utilities
{
    public class EmailUtility
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(EmailUtility));

        private readonly string _smtpServer;
        private readonly int _port;
        private readonly string _senderEmail;
        private readonly string _appPassword;

        public EmailUtility()
        {
            const string ConfigurationFileName = "EmailConfig.xml";
            const string SmtpServerNodeName = "SmtpServer";
            const string SmtpPortNodeName = "SmtpPort";
            const string SenderEmailNodeName = "SenderEmail";
            const string AppPasswordNodeName = "AppPassword";

            string configurationPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigurationFileName);

            try
            {
                XDocument configurationDocument = XDocument.Load(configurationPath);
                XElement rootElement = configurationDocument.Root;

                if (rootElement != null)
                {
                    XElement smtpServerElement = rootElement.Element(SmtpServerNodeName);
                    XElement smtpPortElement = rootElement.Element(SmtpPortNodeName);
                    XElement senderEmailElement = rootElement.Element(SenderEmailNodeName);
                    XElement appPasswordElement = rootElement.Element(AppPasswordNodeName);

                    bool hasSmtpEndpoint = smtpServerElement != null && smtpPortElement != null;
                    bool hasSenderCredentials = senderEmailElement != null && appPasswordElement != null;

                    if (hasSmtpEndpoint && hasSenderCredentials)
                    {
                        _smtpServer = smtpServerElement.Value;
                        _port = int.Parse(smtpPortElement.Value);
                        _senderEmail = senderEmailElement.Value;
                        _appPassword = appPasswordElement.Value;
                    }
                    else
                    {
                        _log.Error($"Faltan elementos XML obligatorios en {ConfigurationFileName}.");
                    }
                }
            }
            catch (FileNotFoundException fileNotFoundException)
            {
                _log.Error(
                    $"No se encontró el archivo de configuración en {configurationPath}.", fileNotFoundException);
            }
            catch (DirectoryNotFoundException directoryNotFoundException)
            {
                _log.Error($"No se encontró el directorio de configuración de {configurationPath}.",
                    directoryNotFoundException);
            }
            catch (XmlException xmlException)
            {
                _log.Error($"El archivo {configurationPath} contiene XML mal formado.", xmlException);
            }
            catch (FormatException formatException)
            {
                _log.Error($"El valor de SmtpPort en {ConfigurationFileName} debe ser un entero.", formatException);
            }
        }

        public bool SendEmail(string recipientEmail, string subject, string body)
        {
            const string SenderDisplayName = "The Last Meow";
            bool isOperationSendEmailSuccessful = false;

            try
            {
                using (MailMessage mailMessage = new MailMessage())
                {
                    mailMessage.From = new MailAddress(_senderEmail, SenderDisplayName);
                    mailMessage.To.Add(recipientEmail);
                    mailMessage.Subject = subject;
                    mailMessage.Body = body;
                    mailMessage.IsBodyHtml = true;

                    using (SmtpClient smtpClient = new SmtpClient(_smtpServer, _port))
                    {
                        smtpClient.Credentials = new NetworkCredential(_senderEmail, _appPassword);
                        smtpClient.EnableSsl = true;
                        smtpClient.Send(mailMessage);
                    }
                }

                isOperationSendEmailSuccessful = true;
            }
            catch (SmtpFailedRecipientException smtpFailedRecipientException)
            {
                _log.ErrorFormat("El servidor SMTP rechazó al destinatario. Código SMTP: {0}.",
                    (int)smtpFailedRecipientException.StatusCode);
            }
            catch (SmtpException smtpException)
            {
                _log.ErrorFormat("Falló la comunicación o autenticación con el servidor SMTP. Código SMTP: {0}.",
                    (int)smtpException.StatusCode);
            }

            return isOperationSendEmailSuccessful;
        }
    }
}
