using System.Windows;

using TLMG.Client.ViewModels;

namespace TLMG.Client.Views
{
    public partial class LeaderboardScreen : LocalizableScreen
    {
        private readonly LeaderboardViewModel _viewModel;

        public LeaderboardScreen(LeaderboardViewModel leaderboardViewModel)
        {
            InitializeComponent();

            _viewModel = leaderboardViewModel;
            DataContext = leaderboardViewModel;

            Loaded += OnScreenLoaded;
            Unloaded += OnScreenUnloaded;
        }

        private void OnScreenLoaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.Activate();
        }

        private void OnScreenUnloaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.Deactivate();
        }
    }
}
