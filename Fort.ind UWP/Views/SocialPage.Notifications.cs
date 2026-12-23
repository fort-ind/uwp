using System;
using System.Linq;
using System.Threading;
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

        private void OnNotificationsReconnected(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: catching up after a reconnect failed", FindMissedNotifications);
        }

        private async void FindMissedNotifications()
        {
            try
            {
                if (IsSignedOut || !_notificationsRequested) return;

                var version = _notificationsVersion;
                var unread = await SocialNotificationService.GetUnreadCountAsync(CancellationToken.None);
                if (version != _notificationsVersion || unread <= 0) return;

                _notificationsStale = true;
                if (IsViewingNotifications()) ReloadMissedNotifications();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not look for missed notifications", ex);
            }
        }

        private async void ReloadMissedNotifications()
        {
            try
            {
                var keepList = _notificationsState == FeedState.Ready || _notificationsState == FeedState.Empty;
                if (!await LoadNotificationsAsync(keepList)) _notificationsStale = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not reload the missed notifications", ex);
            }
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
                if (!cleared.HasValue) return;

                if (cleared.Value)
                {
                    ShowNotificationsCleared();
                    AutomationHelper.AnnounceStatus(this, LocalizedStrings.Get("SocialNotificationsClearedAnnouncement"),
                                                    "SocialNotificationsCleared");
                }
                else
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
