using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private object _pivotItemAtPress;

        public void ScrollToTop()
        {
            ScrollToStart.Of(SelectedList());
        }

        private void AddTabHandlers(EventHookups handlers)
        {
            var pressed = new PointerEventHandler(SocialPivot_PointerPressed);
            var tapped = new TappedEventHandler(SocialPivot_Tapped);
            handlers.Add(() =>
                         {
                             SocialPivot.AddHandler(PointerPressedEvent, pressed, true);
                             SocialPivot.AddHandler(TappedEvent, tapped, true);
                         },
                         () =>
                         {
                             SocialPivot.RemoveHandler(PointerPressedEvent, pressed);
                             SocialPivot.RemoveHandler(TappedEvent, tapped);
                         })
                    .Add(() => SocialNotificationService.UnreadChanged += OnUnreadChanged,
                         () => SocialNotificationService.UnreadChanged -= OnUnreadChanged,
                         UpdateNotificationsHeader);
        }

        private void SocialPivot_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            _pivotItemAtPress = SocialPivot.SelectedItem;
        }

        private void SocialPivot_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var atPress = _pivotItemAtPress;
            _pivotItemAtPress = null;

            var source = e.OriginalSource as DependencyObject;
            var header = source as PivotHeaderItem ?? VisualTreeSearch.FindAncestor<PivotHeaderItem>(source);
            var selected = SocialPivot.SelectedItem as PivotItem;
            if (header == null || selected == null || !ReferenceEquals(selected, atPress)) return;

            if (Equals(header.Content, selected.Header)) ScrollToTop();
        }

        private void Tab_Reselected(object sender, EventArgs e)
        {
            ScrollToTop();
        }

        private ListView SelectedList()
        {
            var feed = TimelineFor(SocialPivot.SelectedItem);
            if (feed != null) return feed.List;

            return (_showingMentions ? _mentionsView : _notificationsView)?.Refresh.List;
        }

        private void OnUnreadChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not update the unread count", UpdateNotificationsHeader);
        }

        private void UpdateNotificationsHeader()
        {
            var count = SocialNotificationService.UnreadCount;
            var name = LocalizedStrings.Get("SocialNotificationsPivotItem/Header");
            NotificationsPivotItem.Header = count > 0 ? LocalizedStrings.Format("UnreadLabelFormat", name, UnreadText.Short(count)) : name;
        }
    }
}
