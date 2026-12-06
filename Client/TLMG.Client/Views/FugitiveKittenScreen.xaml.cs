using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

using TLMG.Client.Models;
using TLMG.Client.ViewModels;

namespace TLMG.Client.Views
{
    public partial class FugitiveKittenScreen : LocalizableScreen
    {
        private const int UrgentCountdownSeconds = 3;

        private const int DoorGlowLeadMilliseconds = 300;
        private const int CounterBeatMilliseconds = 1000;
        private const int CounterBeatPeakMilliseconds = 250;
        private const int CounterBeatSettleMilliseconds = 600;
        private const int KittenVanishMilliseconds = 250;
        private const int CatchPuffMilliseconds = 600;
        private const int CatchPuffPeakMilliseconds = 180;
        private const int CatchPuffStaggerMilliseconds = 40;
        private const int DoorShutMilliseconds = 450;
        private const int ResultFadeInMilliseconds = 350;
        private const int CaughtByOtherPanelDelayMilliseconds = 350;

        private const double NormalScale = 1.0;
        private const double MirroredScale = -1.0;
        private const double CounterBeatPeakScale = 1.18;
        private const double VanishedKittenScale = 0.4;
        private const double PuffStartScale = 0.2;
        private const double PuffEndScale = 1.8;
        private const double PuffPeakOpacity = 0.8;
        private const double HiddenOpacity = 0.0;
        private const double VisibleOpacity = 1.0;
        private const double ClosedShutterScale = 0.0;

        private const double IntroFrameGlowLevel = 0.5;
        private const double HiddenFrameGlowLevel = 1.0 / 3.0;
        private const double NoGlowLevel = 0.0;
        private const double FullStageOpacity = 1.0;
        private const double DimmedStageOpacity = 0.28;

        private const int StarCount = 70;
        private const int StarHorizontalStep = 197;
        private const int StarHorizontalOffset = 53;
        private const int StarVerticalStep = 131;
        private const int StarVerticalOffset = 29;
        private const int LargeStarInterval = 7;
        private const int StarOpacityLevels = 4;
        private const double LargeStarDiameter = 2.8;
        private const double SmallStarDiameter = 1.8;
        private const double StarBaseOpacity = 0.1;
        private const double StarOpacityStep = 0.06;
        private const int SceneWidth = 1280;
        private const int SceneHeight = 720;

        private const string TopLeftDoorPoint = "P1";
        private const string TopRightDoorPoint = "P2";
        private const string BottomLeftDoorPoint = "P3";
        private const string BottomRightDoorPoint = "P4";
        private const string TopBoxPoint = "E1";
        private const string BottomBoxPoint = "E2";

        private const string CaughtByOtherFormatKey = "FugitiveKitten_CaughtByOtherFormat";
        private const string OtherExtraLifeFormatKey = "FugitiveKitten_OtherExtraLifeFormat";
        private const string NicknamePlaceholderFormat = "{0}";
        private const string StarBrushKey = "Brush_White";
        private const string CountdownBrushKey = "Brush_Gold";
        private const string UrgentCountdownBrushKey = "Brush_Error";
        private const string ResultPanelBorderBrushKey = "Brush_Border";
        private const string CaughtPanelBorderBrushKey = "Brush_FugitiveKittenCaughtPanelBorder";
        private const string KittenBodyBrushKey = "Brush_FugitiveKittenBody";
        private const string KittenStripeBrushKey = "Brush_FugitiveKittenStripe";
        private const string KittenCreamBrushKey = "Brush_FugitiveKittenCream";
        private const string KittenBodyBrushKeyFormat = "Brush_FugitiveKitten{0}Body";
        private const string KittenStripeBrushKeyFormat = "Brush_FugitiveKitten{0}Stripe";
        private const string KittenCreamBrushKeyFormat = "Brush_FugitiveKitten{0}Cream";

        private readonly FugitiveKittenViewModel _viewModel;

        private FugitiveKittenScreen(FugitiveKittenViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = _viewModel;
            Loaded += OnFugitiveKittenScreenLoaded;
            Unloaded += OnFugitiveKittenScreenUnloaded;
            DrawStars();
            ApplyKittenColor(_viewModel.KittenColor);
            ShowSceneState(_viewModel.SceneState);
        }

        internal static bool TryCreate(FugitiveKittenViewModel viewModel, out FugitiveKittenScreen screen)
        {
            screen = null;
            bool isCreated = viewModel != null;

            if (isCreated)
            {
                screen = new FugitiveKittenScreen(viewModel);
            }

            return isCreated;
        }

        protected override void UpdateDynamicLabels()
        {
            lblCaughtByOther.Text = FormatWithWinnerNickname(CaughtByOtherFormatKey);
            lblOtherExtraLife.Text = FormatWithWinnerNickname(OtherExtraLifeFormatKey);
        }

        private string FormatWithWinnerNickname(string formatKey)
        {
            string messageFormat = TryFindResource(formatKey) as string ?? NicknamePlaceholderFormat;

            return string.Format(CultureInfo.CurrentCulture, messageFormat, _viewModel.WinnerNickname);
        }

        private void DrawStars()
        {
            for (int starIndex = 0; starIndex < StarCount; starIndex++)
            {
                double starDiameter = SmallStarDiameter;

                if (starIndex % LargeStarInterval == 0)
                {
                    starDiameter = LargeStarDiameter;
                }

                Ellipse star = new Ellipse
                {
                    Width = starDiameter,
                    Height = starDiameter,
                    Fill = (Brush)FindResource(StarBrushKey),
                    Opacity = StarBaseOpacity + (starIndex % StarOpacityLevels) * StarOpacityStep
                };

                Canvas.SetLeft(star, (starIndex * StarHorizontalStep + StarHorizontalOffset) % SceneWidth);
                Canvas.SetTop(star, (starIndex * StarVerticalStep + StarVerticalOffset) % SceneHeight);
                pnlStars.Children.Add(star);
            }
        }

        private void ApplyKittenColor(KittenColor kittenColor)
        {
            Resources[KittenBodyBrushKey] = FindKittenBrush(KittenBodyBrushKeyFormat, kittenColor);
            Resources[KittenStripeBrushKey] = FindKittenBrush(KittenStripeBrushKeyFormat, kittenColor);
            Resources[KittenCreamBrushKey] = FindKittenBrush(KittenCreamBrushKeyFormat, kittenColor);
        }

        private Brush FindKittenBrush(string brushKeyFormat, KittenColor kittenColor)
        {
            string brushKey = string.Format(CultureInfo.InvariantCulture, brushKeyFormat, kittenColor);

            return (Brush)FindResource(brushKey);
        }

        private void ShowSceneState(KittenSceneState sceneState)
        {
            ResetScene();

            if (sceneState == KittenSceneState.Running)
            {
                ShowRunningFrame();
            }
            else if (sceneState == KittenSceneState.Hidden)
            {
                ShowHiddenFrame();
            }
            else if (sceneState == KittenSceneState.Leaving)
            {
                ShowCountdown();
            }
            else if (sceneState == KittenSceneState.Caught)
            {
                ShowCaughtFrame();
            }
            else if (sceneState == KittenSceneState.CaughtByOther)
            {
                ShowCaughtByOtherFrame();
            }
            else if (sceneState == KittenSceneState.Escaped)
            {
                ShowEscapedFrame();
            }
            else
            {
                ShowIntroFrame();
            }
        }

        private void ResetScene()
        {
            StopOpacityAnimations();
            pnlStage.Opacity = FullStageOpacity;
            pnlKitten.Visibility = Visibility.Collapsed;
            pnlDoorBottomLeft.Visibility = Visibility.Visible;
            pnlDoorTopLeftGlow.Opacity = NoGlowLevel;
            pnlDoorTopRightGlow.Opacity = NoGlowLevel;
            pnlDoorBottomLeftGlow.Opacity = NoGlowLevel;
            pnlDoorBottomRightGlow.Opacity = NoGlowLevel;
            pnlBoxTopGlow.Opacity = NoGlowLevel;
            pnlBoxBottomGlow.Opacity = NoGlowLevel;
            pnlDoorTopLeftHoleGlow.Visibility = Visibility.Collapsed;
            pnlDoorTopRightHoleGlow.Visibility = Visibility.Collapsed;
            pnlDoorBottomLeftHoleGlow.Visibility = Visibility.Collapsed;
            pnlDoorBottomRightHoleGlow.Visibility = Visibility.Collapsed;
            rectCaughtOverlay.Visibility = Visibility.Collapsed;
            pnlClosedDoor.Visibility = Visibility.Collapsed;
            pnlCatchPuff.Visibility = Visibility.Collapsed;
            lblGetReady.Visibility = Visibility.Collapsed;
            grdHidingMessage.Visibility = Visibility.Collapsed;
            lblCatchHint.Visibility = Visibility.Visible;
            brdRewardPill.Visibility = Visibility.Visible;
            brdResultPanel.Visibility = Visibility.Collapsed;
            brdResultPanel.BorderBrush = (Brush)FindResource(ResultPanelBorderBrushKey);
            pnlCaughtResult.Visibility = Visibility.Collapsed;
            pnlCaughtByOtherResult.Visibility = Visibility.Collapsed;
            pnlEscapedResult.Visibility = Visibility.Collapsed;
        }

        private void ShowIntroFrame()
        {
            lblGetReady.Visibility = Visibility.Visible;
            AnimateDoorGlow(pnlDoorTopLeftGlow, pnlDoorTopLeftHoleGlow, IntroFrameGlowLevel);
            ShowCountdown();
        }

        private void ShowRunningFrame()
        {
            pnlKitten.Visibility = Visibility.Visible;
            ShowCountdown();
        }

        private void ShowHiddenFrame()
        {
            grdHidingMessage.Visibility = Visibility.Visible;
            AnimateDoorGlow(pnlDoorBottomLeftGlow, pnlDoorBottomLeftHoleGlow, HiddenFrameGlowLevel);
            ShowCountdown();
        }

        private void ShowCaughtFrame()
        {
            ShowResultPanel(pnlCaughtResult, TimeSpan.Zero);
            rectCaughtOverlay.Visibility = Visibility.Visible;
            brdResultPanel.BorderBrush = (Brush)FindResource(CaughtPanelBorderBrushKey);
            ShowCountdown();
        }

        private void ShowCaughtByOtherFrame()
        {
            ShowResultPanel(pnlCaughtByOtherResult, TimeSpan.FromMilliseconds(CaughtByOtherPanelDelayMilliseconds));
            AnimateKittenVanish();
            AnimateCatchPuff();
            ShowCountdown();
        }

        private void ShowEscapedFrame()
        {
            ShowResultPanel(pnlEscapedResult, TimeSpan.Zero);
            pnlDoorBottomLeft.Visibility = Visibility.Collapsed;
            pnlClosedDoor.Visibility = Visibility.Visible;
            AnimateDoorShut();
            ShowCountdown();
        }

        private void ShowResultPanel(StackPanel resultContent, TimeSpan fadeInDelay)
        {
            pnlStage.Opacity = DimmedStageOpacity;
            lblCatchHint.Visibility = Visibility.Collapsed;
            brdRewardPill.Visibility = Visibility.Collapsed;
            brdResultPanel.Visibility = Visibility.Visible;
            resultContent.Visibility = Visibility.Visible;

            DoubleAnimation fadeInAnimation = new DoubleAnimation(
                HiddenOpacity,
                VisibleOpacity,
                TimeSpan.FromMilliseconds(ResultFadeInMilliseconds))
            {
                BeginTime = fadeInDelay
            };

            brdResultPanel.Opacity = HiddenOpacity;
            brdResultPanel.BeginAnimation(OpacityProperty, fadeInAnimation);
        }

        private void ShowCountdown()
        {
            int remainingSeconds = _viewModel.RemainingSeconds;
            bool isUrgentCountdown = remainingSeconds <= UrgentCountdownSeconds;
            string countdownBrushKey = CountdownBrushKey;

            if (isUrgentCountdown)
            {
                countdownBrushKey = UrgentCountdownBrushKey;
            }

            lblCountdown.Text = remainingSeconds.ToString(CultureInfo.CurrentCulture);
            lblCountdown.Foreground = (Brush)FindResource(countdownBrushKey);

            bool isResultShown = brdResultPanel.Visibility == Visibility.Visible;

            if (isUrgentCountdown && !isResultShown)
            {
                AnimateCountdownBeat();
            }
        }

        private void StopOpacityAnimations()
        {
            pnlDoorTopLeftGlow.BeginAnimation(OpacityProperty, null);
            pnlDoorBottomLeftGlow.BeginAnimation(OpacityProperty, null);
            brdResultPanel.BeginAnimation(OpacityProperty, null);
            brdResultPanel.Opacity = VisibleOpacity;
        }

        private void AnimateDoorGlow(UIElement doorGlow, UIElement doorHoleGlow, double glowLevel)
        {
            doorHoleGlow.Visibility = Visibility.Visible;
            TimeSpan glowRiseTime = TimeSpan.FromMilliseconds(DoorGlowLeadMilliseconds * glowLevel);
            DoubleAnimation glowAnimation = new DoubleAnimation(NoGlowLevel, glowLevel, glowRiseTime);

            doorGlow.BeginAnimation(OpacityProperty, glowAnimation);
        }

        private void AnimateCountdownBeat()
        {
            DoubleAnimationUsingKeyFrames beatAnimation = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(CounterBeatMilliseconds)
            };
            beatAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(
                CounterBeatPeakScale,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(CounterBeatPeakMilliseconds)),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));
            beatAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(
                NormalScale,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(CounterBeatSettleMilliseconds)),
                new QuadraticEase { EasingMode = EasingMode.EaseOut }));

            ScaleTransform beatTransform = new ScaleTransform();
            lblCountdown.RenderTransform = beatTransform;
            beatTransform.BeginAnimation(ScaleTransform.ScaleXProperty, beatAnimation);
            beatTransform.BeginAnimation(ScaleTransform.ScaleYProperty, beatAnimation);
        }

        private void AnimateKittenVanish()
        {
            TimeSpan vanishTime = TimeSpan.FromMilliseconds(KittenVanishMilliseconds);
            QuadraticEase vanishEase = new QuadraticEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation shrinkAnimation = new DoubleAnimation(NormalScale, VanishedKittenScale, vanishTime)
            {
                EasingFunction = vanishEase
            };
            DoubleAnimation fadeOutAnimation = new DoubleAnimation(VisibleOpacity, HiddenOpacity, vanishTime)
            {
                EasingFunction = vanishEase
            };

            ScaleTransform vanishTransform = new ScaleTransform();
            pnlVanishingKitten.RenderTransform = vanishTransform;
            pnlCatchPuff.Visibility = Visibility.Visible;
            vanishTransform.BeginAnimation(ScaleTransform.ScaleXProperty, shrinkAnimation);
            vanishTransform.BeginAnimation(ScaleTransform.ScaleYProperty, shrinkAnimation);
            pnlVanishingKitten.BeginAnimation(OpacityProperty, fadeOutAnimation);
        }

        private void AnimateCatchPuff()
        {
            int cloudIndex = 0;

            foreach (UIElement puffCloud in pnlCatchPuffClouds.Children)
            {
                TimeSpan cloudDelay = TimeSpan.FromMilliseconds(cloudIndex * CatchPuffStaggerMilliseconds);
                AnimatePuffCloud(puffCloud, cloudDelay);
                cloudIndex++;
            }
        }

        private void AnimatePuffCloud(UIElement puffCloud, TimeSpan cloudDelay)
        {
            TimeSpan puffTime = TimeSpan.FromMilliseconds(CatchPuffMilliseconds);
            DoubleAnimation growAnimation = new DoubleAnimation(PuffStartScale, PuffEndScale, puffTime)
            {
                BeginTime = cloudDelay,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            DoubleAnimationUsingKeyFrames opacityAnimation = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = cloudDelay,
                Duration = puffTime
            };
            opacityAnimation.KeyFrames.Add(new LinearDoubleKeyFrame(
                PuffPeakOpacity,
                KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(CatchPuffPeakMilliseconds))));
            opacityAnimation.KeyFrames.Add(new LinearDoubleKeyFrame(HiddenOpacity, KeyTime.FromTimeSpan(puffTime)));

            ScaleTransform puffTransform = new ScaleTransform(PuffStartScale, PuffStartScale);
            puffCloud.RenderTransform = puffTransform;
            puffTransform.BeginAnimation(ScaleTransform.ScaleXProperty, growAnimation);
            puffTransform.BeginAnimation(ScaleTransform.ScaleYProperty, growAnimation);
            puffCloud.BeginAnimation(OpacityProperty, opacityAnimation);
        }

        private void AnimateDoorShut()
        {
            DoubleAnimation shutAnimation = new DoubleAnimation(
                ClosedShutterScale,
                NormalScale,
                TimeSpan.FromMilliseconds(DoorShutMilliseconds))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };

            ScaleTransform shutTransform = new ScaleTransform(NormalScale, ClosedShutterScale);
            pnlDoorShutter.RenderTransform = shutTransform;
            shutTransform.BeginAnimation(ScaleTransform.ScaleYProperty, shutAnimation);
        }

        private void OnFugitiveKittenScreenLoaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Activate();
            UpdatePosition();
            UpdateConnectionDisplay();
            ApplyKittenColor(_viewModel.KittenColor);
            ShowSceneState(_viewModel.SceneState);
            Focus();
        }

        private void OnFugitiveKittenScreenUnloaded(object sender, RoutedEventArgs eventArguments)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Deactivate();
            StopOpacityAnimations();
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs eventArguments)
        {
            string propertyName = eventArguments.PropertyName;

            if (!TryApplyPresentationChange(propertyName))
            {
                ApplyMovementAndConnectionChange(propertyName);
            }
        }

        private bool TryApplyPresentationChange(string propertyName)
        {
            bool wasApplied = true;

            if (propertyName == nameof(FugitiveKittenViewModel.SceneState))
            {
                ShowSceneState(_viewModel.SceneState);
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.KittenColor))
            {
                ApplyKittenColor(_viewModel.KittenColor);
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.WinnerNickname))
            {
                UpdateDynamicLabels();
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.RemainingSeconds))
            {
                ShowCountdown();
            }
            else
            {
                wasApplied = false;
            }

            return wasApplied;
        }

        private void ApplyMovementAndConnectionChange(string propertyName)
        {
            bool hasMovementChanged = propertyName == nameof(FugitiveKittenViewModel.Progress)
                || propertyName == nameof(FugitiveKittenViewModel.Origin);

            if (hasMovementChanged
                || propertyName == nameof(FugitiveKittenViewModel.Destination))
            {
                UpdatePosition();
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.IsConnected)
                || propertyName == nameof(FugitiveKittenViewModel.IsWaiting))
            {
                UpdateConnectionDisplay();
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.IsAlternatePose))
            {
                UpdatePosition();
            }
            else if (propertyName == nameof(FugitiveKittenViewModel.GlowPoint))
            {
                UpdateGlow();
            }
        }

        private void UpdateConnectionDisplay()
        {
            Visibility connectionVisibility = Visibility.Visible;

            if (_viewModel.IsConnected)
            {
                connectionVisibility = Visibility.Collapsed;
            }

            lblConnection.Visibility = connectionVisibility;
            Visibility waitingVisibility = Visibility.Collapsed;

            if (_viewModel.IsConnected && _viewModel.IsWaiting)
            {
                waitingVisibility = Visibility.Visible;
            }

            lblWaiting.Visibility = waitingVisibility;

            if (_viewModel.IsWaiting)
            {
                pnlKitten.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateGlow()
        {
            pnlDoorTopLeftGlow.BeginAnimation(OpacityProperty, null);
            pnlDoorTopRightGlow.BeginAnimation(OpacityProperty, null);
            pnlDoorBottomLeftGlow.BeginAnimation(OpacityProperty, null);
            pnlDoorBottomRightGlow.BeginAnimation(OpacityProperty, null);
            pnlDoorTopLeftGlow.Opacity = ResolveGlowOpacity(TopLeftDoorPoint);
            pnlDoorTopRightGlow.Opacity = ResolveGlowOpacity(TopRightDoorPoint);
            pnlDoorBottomLeftGlow.Opacity = ResolveGlowOpacity(BottomLeftDoorPoint);
            pnlDoorBottomRightGlow.Opacity = ResolveGlowOpacity(BottomRightDoorPoint);
            pnlBoxTopGlow.Opacity = ResolveGlowOpacity(TopBoxPoint);
            pnlBoxBottomGlow.Opacity = ResolveGlowOpacity(BottomBoxPoint);
        }

        private double ResolveGlowOpacity(string point)
        {
            double glowOpacity = HiddenOpacity;

            if (_viewModel.GlowPoint == point)
            {
                glowOpacity = VisibleOpacity;
            }

            return glowOpacity;
        }

        private static Point GetPosition(string point)
        {
            const int LeftDoorX = 82;
            const int RightDoorX = 1102;
            const int BoxX = 592;
            const int TopRowY = 326;
            const int BottomRowY = 536;
            int horizontal = LeftDoorX;
            int vertical = TopRowY;

            if (point == TopRightDoorPoint || point == BottomRightDoorPoint)
            {
                horizontal = RightDoorX;
            }
            else if (point == TopBoxPoint || point == BottomBoxPoint)
            {
                horizontal = BoxX;
            }

            bool isBottomRowPoint = IsBottomDoorPoint(point) || point == BottomBoxPoint;
            if (isBottomRowPoint)
            {
                vertical = BottomRowY;
            }

            Point position = new Point(horizontal, vertical);

            return position;
        }

        private void UpdatePosition()
        {
            Point origin = GetPosition(_viewModel.Origin);
            Point destination = GetPosition(_viewModel.Destination);
            Canvas.SetLeft(pnlKitten, origin.X + (destination.X - origin.X) * _viewModel.Progress);
            Canvas.SetTop(pnlKitten, origin.Y + (destination.Y - origin.Y) * _viewModel.Progress);
            pnlKitten.RenderTransformOrigin = new Point(0.5, 0.5);
            double horizontalScale = NormalScale;

            if (destination.X < origin.X)
            {
                horizontalScale = MirroredScale;
            }

            pnlKitten.RenderTransform = new ScaleTransform(horizontalScale, NormalScale);
            bool isFirstPose = _viewModel.IsAlternatePose;
            Visibility firstPoseVisibility = Visibility.Collapsed;
            Visibility secondPoseVisibility = Visibility.Visible;

            if (isFirstPose)
            {
                firstPoseVisibility = Visibility.Visible;
                secondPoseVisibility = Visibility.Collapsed;
            }

            ((UIElement)pnlKitten.Children[0]).Visibility = firstPoseVisibility;
            ((UIElement)pnlKitten.Children[1]).Visibility = secondPoseVisibility;
        }

        private static bool IsBottomDoorPoint(string point)
        {
            return point == BottomLeftDoorPoint || point == BottomRightDoorPoint;
        }
    }
}
