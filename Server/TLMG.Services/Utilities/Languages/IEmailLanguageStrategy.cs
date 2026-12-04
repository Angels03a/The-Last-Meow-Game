namespace TLMG.Services.Utilities.Languages
{
    /// <summary>
    /// Supplies localized verification and password reset subjects and fallback message bodies.
    /// </summary>
    public interface IEmailLanguageStrategy
    {
        string CulturePrefix { get; }
        string LanguageSuffix { get; }

        string GetAccountVerificationSubject();
        string GetPasswordResetSubject();
        string GetAccountVerificationFallback(string code);
        string GetPasswordResetFallback(string code);
    }
}