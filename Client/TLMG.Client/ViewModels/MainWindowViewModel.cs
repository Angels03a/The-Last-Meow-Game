using TLMG.Client.Navigation;

namespace TLMG.Client.ViewModels
{
    public class MainWindowViewModel : ViewModelBase, INavigationHost
    {
        private object _currentScreen;

        public object CurrentScreen
        {
            get { return _currentScreen; }
            set { SetProperty(ref _currentScreen, value); }
        }
    }
}