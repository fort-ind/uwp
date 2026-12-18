using System;
using Microsoft.Xaml.Interactivity;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed class HideWithKeyboardBehavior : Behavior<FrameworkElement>
    {
        private InputPane _keyboard;

        protected override void OnAttached()
        {
            base.OnAttached();
            if (!DeviceKind.IsPhone) return;

            try
            {
                _keyboard = InputPane.GetForCurrentView();
                _keyboard.Showing += OnKeyboardShowing;
                _keyboard.Hiding += OnKeyboardHiding;
                Apply(_keyboard.OccludedRect.Height > 0);
            }
            catch (Exception ex)
            {
                AppLog.Error("HideWithKeyboardBehavior: could not follow the keyboard", ex);
            }
        }

        protected override void OnDetaching()
        {
            try
            {
                if (_keyboard != null)
                {
                    _keyboard.Showing -= OnKeyboardShowing;
                    _keyboard.Hiding -= OnKeyboardHiding;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("HideWithKeyboardBehavior: could not let go of the keyboard", ex);
            }

            _keyboard = null;
            base.OnDetaching();
        }

        private void OnKeyboardShowing(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            Apply(true);
        }

        private void OnKeyboardHiding(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            Apply(false);
        }

        private void Apply(bool keyboardShown)
        {
            if (AssociatedObject != null) AssociatedObject.Visibility = keyboardShown ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
