using System;
using System.Linq;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private SocialFeedItem LiveNotificationRow(SocialNotification notification)
        {
            var grouping = SocialNotificationService.GroupsNotifications;
            var key = grouping ? SocialFeedItem.GroupKeyOf(notification) : null;
            var existing = key == null
                           ? null
                           : _notifications.FirstOrDefault(row => string.Equals(row.GroupKey, key, StringComparison.Ordinal));
            if (existing == null)
            {
                return SocialFeedItem.FromNotifications(new[] { notification }, 1, grouping).FirstOrDefault();
            }

            var merged = SocialFeedItem.MergeLive(existing, notification);
            if (merged != null) _notifications.RemoveWhere(row => ReferenceEquals(row, existing));
            return merged;
        }

        private void OnNotificationsFlushed(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not clear the notifications", ShowNotificationsCleared);
        }

        private void ShowNotificationsCleared()
        {
            if (IsSignedOut || !_notificationsRequested) return;

            _notificationsVersion++;
            _notifications.ReplaceAll(new SocialFeedItem[0], false);
            SetNotificationsState(FeedState.Empty);
        }

        private void OnNotificationGroupingChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not regroup the notifications", () =>
            {
                if (IsSignedOut || !_notificationsRequested) return;

                if (SocialPivot.SelectedItem == NotificationsPivotItem && !_showingMentions) LoadNotifications();
                else _notificationsStale = true;
            });
        }

        private async void MarkAllNotificationsRead_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (var item in _notifications) item.IsUnread = false;
                _unseenLiveNotifications = false;

                await SocialNotificationService.MarkAllReadAsync();
                AutomationHelper.AnnounceStatus(this, LocalizedStrings.Get("SocialNotificationsMarkedReadAnnouncement"),
                                                "SocialNotificationsMarkedRead");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not mark the notifications read", ex);
            }
        }

        private async void ClearNotifications_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var confirmed = await DialogService.ShowConfirmAsync(this,
                                                                     LocalizedStrings.Get("SocialNotificationsClearTitle"),
                                                                     LocalizedStrings.Get("SocialNotificationsClearBody"),
                                                                     LocalizedStrings.Get("SocialNotificationsClearConfirm"),
                                                                     LocalizedStrings.Get("DialogCancel"),
                                                                     ContentDialogButton.Close);
                if (!confirmed) return;

                var cleared = await SocialNotificationService.FlushAsync(this);
                if (cleared == true)
                {
                    ShowNotificationsCleared();
                    AutomationHelper.AnnounceStatus(this, LocalizedStrings.Get("SocialNotificationsClearedAnnouncement"),
                                                    "SocialNotificationsCleared");
                }
                else if (cleared == false)
                {
                    await DialogService.ShowMessageAsync(this,
                                                         LocalizedStrings.Get("SocialNotificationsClearFailedTitle"),
                                                         LocalizedStrings.Get("SocialActionErrorGeneric"),
                                                         LocalizedStrings.Get("DialogOk"));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not clear the notifications", ex);
            }
        }
    }
}
