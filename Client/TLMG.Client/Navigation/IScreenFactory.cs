namespace TLMG.Client.Navigation
{
    /// <summary>Creates screens with their view models assigned.</summary>
    public interface IScreenFactory
    {
        /// <summary>Creates the screen for the given destination.</summary>
        /// <param name="screenId">Destination screen.</param>
        /// <param name="parameter">Optional navigation parameter.</param>
        /// <returns>The view and its view model.</returns>
        ScreenEntry Create(ScreenId screenId, object parameter);
    }
}