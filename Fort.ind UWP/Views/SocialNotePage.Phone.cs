using System;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class SocialNotePage
    {
        private void SetUpPhoneCommands()
        {
            if (!DeviceKind.IsPhone) return;

            FindName("PhoneCommandBar");
            RefreshButton.Visibility = Visibility.Collapsed;
        }

        private void ShowReplyBox(bool shown)
        {
            var visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            ReplyBoxSlot.Visibility = visibility;
            if (PhoneReplyCommand != null) PhoneReplyCommand.Visibility = visibility;
        }

        private void PhoneReplyCommand_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                FocusReplyBox();
                TouchKeyboard.Show();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotePage: could not start a reply", ex);
            }
        }
    }
}
