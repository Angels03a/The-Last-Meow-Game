namespace TLMG.Client.Navigation
{
    /// <summary>Provides screen navigation for view models without requiring them to know the views.</summary>
    public interface INavigationManager
    {
        /// <summary>Shows the destination and records the current screen in navigation history.</summary>
        /// <param name="screenId">Destination screen.</param>
        void NavigateTo(ScreenId screenId);

        /// <summary>
        /// Shows the destination with its parameter and records the current screen in navigation history.
        /// </summary>
        /// <param name="screenId">Destination screen.</param>
        /// <param name="parameter">Optional navigation parameter.</param>
        void NavigateTo(ScreenId screenId, object parameter);

        /// <summary>Shows the destination without recording the current screen in navigation history.</summary>
        /// <param name="screenId">Destination screen.</param>
        void NavigateToWithoutHistory(ScreenId screenId);

        /// <summary>
        /// Shows the destination with its parameter without recording the current screen in navigation history.
        /// </summary>
        /// <param name="screenId">Destination screen.</param>
        /// <param name="parameter">Optional navigation parameter.</param>
        void NavigateToWithoutHistory(ScreenId screenId, object parameter);

        /// <summary>Returns to the previous screen or to the main menu when history is empty.</summary>
        void GoBack();

        /// <summary>Clears screen navigation history.</summary>
        void ClearHistory();
    }
}