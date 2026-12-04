using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;

using TLMG.Client.ViewModels;

namespace TLMG.Client.Views
{
    public partial class HowToPlayScreen : LocalizableScreen
    {
        private const int StepNumberOffset = 1;

        private readonly HowToPlayViewModel _viewModel;
        private readonly StepData[] _steps;

        public HowToPlayScreen(HowToPlayViewModel howToPlayViewModel)
        {
            InitializeComponent();

            _viewModel = howToPlayViewModel;
            DataContext = howToPlayViewModel;

            _steps = new StepData[]
            {
                new StepData
                {
                    ContentGrid = grdStep1,
                    SidebarButton = btnStep1,
                    PaginationDot = ellDot1,
                    Emoji = "🃏",
                    TitleResourceKey = "HowToPlay_MenuStep1"
                },
                new StepData
                {
                    ContentGrid = grdStep2,
                    SidebarButton = btnStep2,
                    PaginationDot = ellDot2,
                    Emoji = "🐾",
                    TitleResourceKey = "HowToPlay_MenuStep2"
                },
                new StepData
                {
                    ContentGrid = grdStep3,
                    SidebarButton = btnStep3,
                    PaginationDot = ellDot3,
                    Emoji = "💬",
                    TitleResourceKey = "HowToPlay_MenuStep3"
                },
                new StepData
                {
                    ContentGrid = grdStep4,
                    SidebarButton = btnStep4,
                    PaginationDot = ellDot4,
                    Emoji = "🎯",
                    TitleResourceKey = "HowToPlay_MenuStep4"
                },
                new StepData
                {
                    ContentGrid = grdStep5,
                    SidebarButton = btnStep5,
                    PaginationDot = ellDot5,
                    Emoji = "⚙️",
                    TitleResourceKey = "HowToPlay_MenuStep5"
                }
            };

            Loaded += OnScreenLoaded;
            Unloaded += OnScreenUnloaded;

            UpdateStepVisibility();
        }

        protected override void UpdateDynamicLabels()
        {
            RefreshStepIndicatorText();
        }

        private void RefreshStepIndicatorText()
        {
            string format = TryFindResource("HowToPlay_StepIndicatorFormat") as string;
            if (!string.IsNullOrEmpty(format))
            {
                lblStepIndicator.Text = string.Format(format, _viewModel.CurrentStep, _viewModel.StepCount);
            }
        }

        private void UpdateStepVisibility()
        {
            for (int stepIndex = 0; stepIndex < _steps.Length; stepIndex++)
            {
                StepData step = _steps[stepIndex];
                bool isActive = (stepIndex + StepNumberOffset) == _viewModel.CurrentStep;

                Visibility contentVisibility = Visibility.Collapsed;
                string paginationDotTag = string.Empty;

                if (isActive)
                {
                    contentVisibility = Visibility.Visible;
                    paginationDotTag = "Active";
                }

                step.ContentGrid.Visibility = contentVisibility;
                step.SidebarButton.IsDefault = isActive;
                step.PaginationDot.Tag = paginationDotTag;

                if (isActive)
                {
                    lblHeaderEmoji.Text = step.Emoji;
                    lblStepTitle.SetResourceReference(TextBlock.TextProperty, step.TitleResourceKey);
                }
            }

            RefreshStepIndicatorText();

            Visibility previousButtonVisibility = Visibility.Visible;

            if (_viewModel.IsFirstStep)
            {
                previousButtonVisibility = Visibility.Hidden;
            }

            btnPrevious.Visibility = previousButtonVisibility;
            string nextButtonResourceKey = "HowToPlay_NextButton";

            if (_viewModel.IsLastStep)
            {
                nextButtonResourceKey = "HowToPlay_FinishButton";
            }

            btnNext.SetResourceReference(ContentControl.ContentProperty, nextButtonResourceKey);
        }

        private void OnScreenLoaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateStepVisibility();
        }

        private void OnScreenUnloaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs eventArguments)
        {
            if (eventArguments.PropertyName == nameof(HowToPlayViewModel.CurrentStep))
            {
                UpdateStepVisibility();
            }
        }

        private sealed class StepData
        {
            public Grid ContentGrid { get; set; }

            public Button SidebarButton { get; set; }

            public Ellipse PaginationDot { get; set; }

            public string Emoji { get; set; }

            public string TitleResourceKey { get; set; }
        }
    }
}