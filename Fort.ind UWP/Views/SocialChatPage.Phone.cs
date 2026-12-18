using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls.Primitives;

namespace Fort.ind_UWP
{
    public sealed partial class SocialChatPage
    {
        private void SetUpPhoneCommands()
        {
            if (!DeviceKind.IsPhone) return;

            FindName("PhoneCommandBar");

            NewChatButton.Visibility = Visibility.Collapsed;
            NewChatFlyout.Placement = FlyoutPlacementMode.Top;
        }

        private void PhoneNewChatCommand_Click(object sender, RoutedEventArgs e)
        {
            NewChatFlyout.ShowAt(PhoneNewChatCommand);
        }
    }
}
