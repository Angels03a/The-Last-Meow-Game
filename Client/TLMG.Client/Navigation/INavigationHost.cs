namespace TLMG.Client.Navigation
{
    /// <summary>Hosts the current screen.</summary>
    public interface INavigationHost
    {
        /// <summary>The screen currently on display.</summary>
        object CurrentScreen { get; set; }
    }
}