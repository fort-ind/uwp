using System;
using System.Linq;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SettingsPersonalizationPage
    {
        private void LoadInkControls()
        {
            if (DeviceKind.IsPhone)
            {
                InkMouseToggle.Visibility = Visibility.Collapsed;
                InkMouseDescriptionText.Visibility = Visibility.Collapsed;
                InkTouchPanToggle.Margin = new Thickness(0);
            }

            InkMouseToggle.IsOn = InkSettingsService.InkWithMouse;
            InkTouchPanToggle.IsOn = InkSettingsService.TouchPansAfterPen;
            if (!ApiContracts.Has1803) InkPenTextModeCombo.Items.Remove(InkPenTextModeWindowsView);
            var mode = InkSettingsService.PenTextMode.ToString();
            InkPenTextModeCombo.SelectedItem = InkPenTextModeCombo.Items
                                                                  .OfType<ComboBoxItem>()
                                                                  .FirstOrDefault(item => string.Equals(item.Tag as string, mode, StringComparison.Ordinal));
            InkHandwritingFontToggle.IsOn = InkSettingsService.HandwritingFont;
            UpdateHandwritingFontEnabled();
        }

        private PenTextMode SelectedPenTextMode()
        {
            PenTextMode mode;
            var tag = (InkPenTextModeCombo.SelectedItem as ComboBoxItem)?.Tag as string;
            return tag != null && Enum.TryParse(tag, out mode) ? mode : PenTextMode.WriteOnBox;
        }

        private void UpdateHandwritingFontEnabled()
        {
            InkHandwritingFontToggle.IsEnabled = SelectedPenTextMode() != PenTextMode.Off;
        }

        private void InkMouseToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;
            InkSettingsService.InkWithMouse = InkMouseToggle.IsOn;
        }

        private void InkTouchPanToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;
            InkSettingsService.TouchPansAfterPen = InkTouchPanToggle.IsOn;
        }

        private void InkPenTextModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateHandwritingFontEnabled();

            if (_loadingSettings) return;
            InkSettingsService.PenTextMode = SelectedPenTextMode();
        }

        private void InkHandwritingFontToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;
            InkSettingsService.HandwritingFont = InkHandwritingFontToggle.IsOn;
        }
    }
}
