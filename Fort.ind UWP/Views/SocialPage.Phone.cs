using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private void SetUpPhoneCommands()
        {
            if (!DeviceKind.IsPhone) return;

            FindName("PhoneCommandBar");

            SocialPivot.RightHeader = null;
            TagsFlyout.Placement = FlyoutPlacementMode.Top;
            TimelineFilterFlyout.Placement = FlyoutPlacementMode.Top;
        }

        private void PhoneHashtagsCommand_Click(object sender, RoutedEventArgs e)
        {
            TagsFlyout.ShowAt(PhoneHashtagsCommand);
        }

        private void PhoneFilterCommand_Click(object sender, RoutedEventArgs e)
        {
            TimelineFilterFlyout.ShowAt(PhoneFilterCommand);
        }

        private void ShowPhoneNewNote(bool shown)
        {
            if (PhoneNewNoteCommand != null) PhoneNewNoteCommand.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowPhoneFilter(bool shown, bool enabled, bool active, string name)
        {
            if (PhoneFilterCommand == null) return;

            PhoneFilterCommand.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown) return;

            PhoneFilterCommand.IsEnabled = enabled;
            AutomationProperties.SetName(PhoneFilterCommand, name);

            if (active) PhoneFilterCommand.Style = (Style)Resources["PhoneActiveCommandStyle"];
            else PhoneFilterCommand.ClearValue(FrameworkElement.StyleProperty);
        }
    }
}
