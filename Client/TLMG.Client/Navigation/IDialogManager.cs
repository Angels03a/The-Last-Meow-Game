using TLMG.Client.Models;

namespace TLMG.Client.Navigation
{
    /// <summary>Provides dialogs to view models and resolves resource keys in the active language (D-64).</summary>
    public interface IDialogManager
    {
        /// <summary>Shows an error to the player.</summary>
        /// <param name="errorKey">Server error key or client resource key.</param>
        void ShowError(string errorKey);

        /// <summary>Shows a success message with a single acknowledgment button.</summary>
        /// <param name="messageKey">Message resource key.</param>
        void ShowMessage(string messageKey);

        /// <summary>Asks the player to confirm or cancel an action.</summary>
        /// <param name="messageKey">Message resource key.</param>
        /// <param name="titleKey">Title resource key.</param>
        /// <returns><c>true</c> when the player confirms and <c>false</c> when the player cancels.</returns>
        bool Confirm(string messageKey, string titleKey);

        /// <summary>Shows a custom confirmation dialog and records the selected response.</summary>
        /// <param name="messageKey">Message resource key.</param>
        /// <param name="titleKey">Title resource key.</param>
        /// <returns>The response selected by the player.</returns>
        DialogResult ConfirmWithResult(string messageKey, string titleKey);
    }
}