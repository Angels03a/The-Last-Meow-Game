namespace TLMG.Services.Utilities.Languages
{
    /// <summary>
    /// Supplies localized verification and password reset subjects and fallback message bodies.
    /// </summary>
    public interface IEmailLanguageStrategy
    {
        /// <summary>Gets the culture prefix that selects this language.</summary>
        string CulturePrefix { get; }
        /// <summary>Gets the suffix appended to template names of this language.</summary>
        string LanguageSuffix { get; }

        /// <summary>Gets the subject of the account verification email.</summary>
        /// <returns>Localized subject.</returns>
        string GetAccountVerificationSubject();
        /// <summary>Gets the subject of the password reset email.</summary>
        /// <returns>Localized subject.</returns>
        string GetPasswordResetSubject();
        /// <summary>Builds the account verification body used when no template is available.</summary>
        /// <param name="code">Verification code to include.</param>
        /// <returns>Localized message body.</returns>
        string GetAccountVerificationFallback(string code);
        /// <summary>Builds the password reset body used when no template is available.</summary>
        /// <param name="code">Verification code to include.</param>
        /// <returns>Localized message body.</returns>
        string GetPasswordResetFallback(string code);
    }
}