using System.Windows;
using System.Windows.Input;

namespace TLMG.Client.Behaviors
{
    public static class WaitCursorBehavior
    {
        private const string IsBusyPropertyName = "IsBusy";

        public static readonly DependencyProperty IsBusyProperty = DependencyProperty.RegisterAttached(
            IsBusyPropertyName,
            typeof(bool),
            typeof(WaitCursorBehavior),
            new PropertyMetadata(false, OnIsBusyChanged));

        public static bool GetIsBusy(DependencyObject element)
        {
            bool isBusy = element != null && (bool)element.GetValue(IsBusyProperty);

            return isBusy;
        }

        public static void SetIsBusy(DependencyObject element, bool isBusy)
        {
            if (element != null)
            {
                element.SetValue(IsBusyProperty, isBusy);
            }
        }

        private static void OnIsBusyChanged(DependencyObject element,
            DependencyPropertyChangedEventArgs eventArguments)
        {
            bool isBusy = (bool)eventArguments.NewValue;
            FrameworkElement frameworkElement = element as FrameworkElement;

            if (frameworkElement != null)
            {
                frameworkElement.Unloaded -= OnElementUnloaded;
            }

            Cursor overrideCursor = null;

            if (isBusy)
            {
                overrideCursor = Cursors.Wait;
            }

            Mouse.OverrideCursor = overrideCursor;

            if (isBusy && frameworkElement != null)
            {
                frameworkElement.Unloaded += OnElementUnloaded;
            }
        }

        private static void OnElementUnloaded(object sender, RoutedEventArgs eventArguments)
        {
            DependencyObject element = sender as DependencyObject;

            if (GetIsBusy(element))
            {
                Mouse.OverrideCursor = null;
            }
        }
    }
}
