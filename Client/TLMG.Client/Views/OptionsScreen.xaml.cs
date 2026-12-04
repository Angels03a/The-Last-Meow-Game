using System.ComponentModel;
using System.Windows;

using TLMG.Client.ViewModels;

namespace TLMG.Client.Views
{
    public partial class OptionsScreen : LocalizableScreen
    {
        private const string ActiveLanguageButtonStyleKey = "LanguageButtonActiveStyle";
        private const string InactiveLanguageButtonStyleKey = "LanguageButtonInactiveStyle";

        private readonly OptionsViewModel _viewModel;

        public OptionsScreen(OptionsViewModel optionsViewModel)
        {
            InitializeComponent();

            _viewModel = optionsViewModel;
            DataContext = optionsViewModel;

            Loaded += OnScreenLoaded;
            Unloaded += OnScreenUnloaded;
        }

        private void OnScreenLoaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Activate();
            ShowActiveLanguageButton();
        }

        private void OnScreenUnloaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Deactivate();
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs eventArguments)
        {
            if (eventArguments.PropertyName == nameof(OptionsViewModel.IsEnglishActive))
            {
                ShowActiveLanguageButton();
            }
        }

        private void ShowActiveLanguageButton()
        {
            Style activeStyle = (Style)FindResource(ActiveLanguageButtonStyleKey);
            Style inactiveStyle = (Style)FindResource(InactiveLanguageButtonStyleKey);

            Style englishStyle = inactiveStyle;
            Style spanishStyle = activeStyle;

            if (_viewModel.IsEnglishActive)
            {
                englishStyle = activeStyle;
                spanishStyle = inactiveStyle;
            }

            btnLanguageEnglish.Style = englishStyle;
            btnLanguageSpanish.Style = spanishStyle;
        }
    }
}
