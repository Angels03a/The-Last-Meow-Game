using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace TLMG.Client.Views
{
    public partial class LoadingScreen : UserControl
    {
        private const int LoadingAnimationDurationSeconds = 3;
        private const double InitialLoadingBarWidthPixels = 0.0;
        private const double TargetLoadingBarWidthPixels = 410.0;

        public LoadingScreen()
        {
            InitializeComponent();
            Loaded += OnScreenLoaded;
        }

        public event EventHandler LoadingCompleted;

        private void OnScreenLoaded(object sender, RoutedEventArgs eventArguments)
        {
            DoubleAnimation loadingAnimation = new DoubleAnimation
            {
                From = InitialLoadingBarWidthPixels,
                To = TargetLoadingBarWidthPixels,
                Duration = new Duration(TimeSpan.FromSeconds(LoadingAnimationDurationSeconds)),
                EasingFunction = new QuadraticEase
                {
                    EasingMode = EasingMode.EaseInOut
                }
            };

            loadingAnimation.Completed += OnLoadingAnimationCompleted;

            rectLoadingBar.BeginAnimation(
                System.Windows.Shapes.Rectangle.WidthProperty,
                loadingAnimation);
        }

        private void OnLoadingAnimationCompleted(object sender, EventArgs eventArguments)
        {
            LoadingCompleted?.Invoke(this, EventArgs.Empty);
        }
    }
}