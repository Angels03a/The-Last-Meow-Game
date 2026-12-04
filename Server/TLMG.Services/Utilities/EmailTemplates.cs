using System;
using System.IO;

using log4net;

using TLMG.Services.Utilities.Languages;

namespace TLMG.Services.Utilities
{
    public static class EmailTemplates
    {

        private const string CodePlaceholder = "{{CODE}}";
        private static readonly ILog _log = LogManager.GetLogger(typeof(EmailTemplates));
        private static readonly EmailLanguageStrategyFactory _strategyFactory = new EmailLanguageStrategyFactory();

        private static string GetTemplateContent(string templateBaseName, IEmailLanguageStrategy languageStrategy, 
            string fallbackContent)
        {
            const string HtmlExtension = ".html";
            string baseDirectoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");

            string content = fallbackContent;
            string fileName = templateBaseName + languageStrategy.LanguageSuffix + HtmlExtension;
            string templatePath = Path.Combine(baseDirectoryPath, fileName);

            try
            {
                content = File.ReadAllText(templatePath);
            }
            catch (FileNotFoundException exception)
            {
                _log.Error($"No se encontró el archivo de plantilla: {templatePath}", exception);
            }
            catch (DirectoryNotFoundException exception)
            {
                _log.Error($"No se encontró el directorio de plantillas: {baseDirectoryPath}", exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                _log.Error($"Se denegó la lectura de la plantilla: {templatePath}", exception);
            }
            catch (IOException exception)
            {
                _log.Error($"Error de entrada/salida al leer la plantilla: {templatePath}", exception);
            }

            return content;
        }

        public static string GetAccountVerificationBody(string code, string cultureCode)
        {
            IEmailLanguageStrategy strategy = _strategyFactory.GetStrategy(cultureCode);
            string fallbackContent = strategy.GetAccountVerificationFallback(code);
            string htmlContent = GetTemplateContent("AccountVerification", strategy, fallbackContent);

            string formattedBody = htmlContent.Replace(CodePlaceholder, code);
            return formattedBody;
        }

        public static string GetPasswordResetBody(string code, string cultureCode)
        {
            IEmailLanguageStrategy strategy = _strategyFactory.GetStrategy(cultureCode);
            string fallbackContent = strategy.GetPasswordResetFallback(code);
            string htmlContent = GetTemplateContent("PasswordReset", strategy, fallbackContent);

            string formattedBody = htmlContent.Replace(CodePlaceholder, code);
            return formattedBody;
        }

        public static string GetAccountVerificationSubject(string cultureCode)
        {
            IEmailLanguageStrategy strategy = _strategyFactory.GetStrategy(cultureCode);
            string subject = strategy.GetAccountVerificationSubject();
            return subject;
        }

        public static string GetPasswordResetSubject(string cultureCode)
        {
            IEmailLanguageStrategy strategy = _strategyFactory.GetStrategy(cultureCode);
            string subject = strategy.GetPasswordResetSubject();
            return subject;
        }
    }
}