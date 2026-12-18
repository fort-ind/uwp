using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class SocialComposer
    {
        private const double PhonePostButtonWidth = 72;

        private void ApplyPhoneTools(bool reply)
        {
            if (!DeviceKind.IsPhone) return;

            PhoneAttachButton.Visibility = AttachButton.Visibility;
            AttachButton.Visibility = Visibility.Collapsed;
            InkButton.Visibility = Visibility.Collapsed;
            PollToggle.Visibility = Visibility.Collapsed;
            PreviewToggle.Visibility = Visibility.Collapsed;
            ScheduleMenuButton.Visibility = Visibility.Collapsed;
            PostButton.MinWidth = PhonePostButtonWidth;

            PhonePollItem.Visibility = Shown(!reply);
            PhonePreviewItem.Visibility = Shown(!reply);
            PhoneHandwriteItem.Visibility = Shown(InkToolsAllowed);
            PhoneDrawItem.Visibility = Shown(InkToolsAllowed);
            PhoneScheduleItem.Visibility = Shown(SchedulingOffered);
            PhoneToolsSeparator.Visibility = Shown(!reply);
        }

        private void MoreMenu_Opening(object sender, object e)
        {
            if (!DeviceKind.IsPhone) return;

            PhonePollItem.IsChecked = PollToggle.IsChecked.GetValueOrDefault();
            PhonePreviewItem.IsChecked = PreviewToggle.IsChecked.GetValueOrDefault();
            PhoneHandwriteItem.IsChecked = HandwritePad != null && HandwritePad.IsShown();
            PhoneHandwriteItem.IsEnabled = InkButton.IsEnabled;
            PhoneDrawItem.IsEnabled = InkButton.IsEnabled && _attachments.Count < AppConstants.SocialAttachmentLimit;
            PhoneScheduleItem.IsEnabled = ScheduleItem.IsEnabled;
        }

        private void PhonePollItem_Click(object sender, RoutedEventArgs e)
        {
            PollToggle.IsChecked = PhonePollItem.IsChecked;
            PollToggle_Click(PollToggle, e);
        }

        private void PhonePreviewItem_Click(object sender, RoutedEventArgs e)
        {
            PreviewToggle.IsChecked = PhonePreviewItem.IsChecked;
            PreviewToggle_Click(PreviewToggle, e);
        }

        private void PhoneHandwriteItem_Click(object sender, RoutedEventArgs e)
        {
            if (PhoneHandwriteItem.IsChecked) ShowHandwritePad();
            else HideHandwritePad();
        }
    }
}
