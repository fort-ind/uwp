using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialComposer
    {
        private const double PhonePostButtonWidth = 72;

        private const double PhoneEditorHeight = 96;

        private const double PhoneTouchTarget = 40;

        private bool _fillsPage;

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

            if (!reply) FillPage();
        }

        private void FillPage()
        {
            if (_fillsPage) return;
            _fillsPage = true;

            PanelGap.SetColumns(RootGrid, 0);
            RootGrid.Children.Remove(AvatarPicture);
            AvatarPicture.Margin = new Thickness(0, 0, 12, 0);
            HeaderRow.Children.Insert(0, AvatarPicture);
            HeaderRow.Margin = new Thickness(0, 0, 0, 8);
            VisibilityButton.Margin = new Thickness(0);
            VisibilityButton.VerticalAlignment = VerticalAlignment.Center;
            VisibilityButton.MinHeight = PhoneTouchTarget;

            Grid.SetColumn(BodyScroller, 0);
            Grid.SetColumnSpan(BodyScroller, 2);
            BodyScroller.Padding = new Thickness(0);
            BodyPanel.Padding = new Thickness(0);
            BodyPanel.VerticalAlignment = VerticalAlignment.Top;

            Editor.MinHeight = PhoneEditorHeight;
            BodyScroller.SizeChanged += (sender, e) => StretchEditor();
            BodyPanel.SizeChanged += (sender, e) => StretchEditor();
        }

        private void StretchEditor()
        {
            if (BodyScroller.ActualHeight <= 0) return;

            var others = BodyPanel.ActualHeight - Editor.ActualHeight;
            var height = Math.Max(PhoneEditorHeight, Math.Floor(BodyScroller.ActualHeight - others));
            if (Math.Abs(height - Editor.MinHeight) >= 1) Editor.MinHeight = height;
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
