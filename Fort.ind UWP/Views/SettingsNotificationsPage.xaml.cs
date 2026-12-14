using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    public sealed partial class SettingsNotificationsPage : Page, IShellContentPage, ISettingsSubpage
    {
        private bool _loadingSettings = true;

        private string _pendingRevealSection;

        private readonly EventHookups _handlers = new EventHookups();

        public SettingsNotificationsPage()
        {
            this.InitializeComponent();

            LoadSettingsControls();

            AddFilterHandler(_handlers);

            Loaded += SettingsNotificationsPage_Loaded;
            Unloaded += SettingsNotificationsPage_Unloaded;
        }

        public Control ContentRegion
        {
            get { return PageScrollViewer; }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (e.NavigationMode == NavigationMode.New) _pendingRevealSection = e.Parameter as string;
        }

        private void SettingsNotificationsPage_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                UpdateTileNotificationsVisibility();
                UpdateBackgroundDeniedNotice(false);
                _handlers.Attach();
                LoadFilters();
                RevealPendingSection();
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: Loaded failed", ex);
            }
        }

        private void SettingsNotificationsPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
        }

        private void LoadSettingsControls()
        {
            _loadingSettings = true;
            try
            {
                SocialNotificationsToggle.IsOn = SocialNotificationService.Enabled;
                SocialBackgroundCheckToggle.IsOn = SocialNotificationService.BackgroundCheckEnabled;
                SocialBackgroundCheckToggle.IsEnabled = SocialNotificationsToggle.IsOn;
                UpdateBackgroundDeniedNotice(false);

                TileBadgeToggle.IsOn = LiveTileService.BadgeEnabled;
                SocialGroupNotificationsToggle.IsOn = SocialNotificationService.GroupsNotifications;

                UpdateTileNotificationsVisibility();
                TileNotificationsToggle.IsOn = SocialTileService.PreviewsEnabled;
                LockScreenSendersToggle.IsOn = SocialTileService.LockScreenShowsSenders;
                LockScreenSendersToggle.IsEnabled = TileNotificationsToggle.IsOn;

                TileFeedPanel.Visibility = SocialTileService.StartShowsLiveTiles ? Visibility.Visible : Visibility.Collapsed;
                TileFeedToggle.IsOn = SocialFeedTileService.Enabled;
                TileFeedAvatarsToggle.IsOn = SocialFeedTileService.ShowAvatars;
                SelectFeedInterval(SocialFeedTileService.IntervalMinutes);
                UpdateTileFeedEnabled();
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: LoadSettingsControls failed", ex);
            }
            finally
            {
                _loadingSettings = false;
            }
        }

        private async void SocialNotificationsToggle_Toggled(object sender, RoutedEventArgs e)
        {
            SocialBackgroundCheckToggle.IsEnabled = SocialNotificationsToggle.IsOn;

            if (_loadingSettings) return;

            try
            {
                SocialNotificationService.Enabled = SocialNotificationsToggle.IsOn;
                UpdateTileNotificationsVisibility();

                await SocialNotificationService.ReconcileAsync();
                UpdateBackgroundDeniedNotice(true);
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not apply the notifications setting", ex);
            }
        }

        private void SocialGroupNotificationsToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;

            try
            {
                SocialNotificationService.GroupsNotifications = SocialGroupNotificationsToggle.IsOn;
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not change notification grouping", ex);
            }
        }

        private async void SocialBackgroundCheckToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;

            try
            {
                SocialNotificationService.BackgroundCheckEnabled = SocialBackgroundCheckToggle.IsOn;

                await SocialNotificationService.UpdateBackgroundCheckAsync();
                UpdateBackgroundDeniedNotice(true);
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not apply the background check setting", ex);
            }
        }

        private void UpdateBackgroundDeniedNotice(bool announce)
        {
            var denied = SocialNotificationsToggle.IsOn && SocialBackgroundCheckToggle.IsOn &&
                         SocialNotificationService.BackgroundAccessDenied;
            var wasVisible = SocialNotificationsBackgroundDenied.IsShown();

            SocialNotificationsBackgroundDenied.Visibility = denied ? Visibility.Visible : Visibility.Collapsed;

            if (announce && denied && !wasVisible)
            {
                AutomationHelper.AnnounceLiveRegion(SocialNotificationsBackgroundDenied);
            }
        }

        private async void SocialNotificationsLockScreenLink_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:lockscreen"));
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not open lock screen settings", ex);
            }
        }

        private void TileBadgeToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;
            LiveTileService.BadgeEnabled = TileBadgeToggle.IsOn;

            if (TileBadgeToggle.IsOn)
            {
                SocialNotificationService.ReapplyBadge();
            }
        }

        private void UpdateTileNotificationsVisibility()
        {
            var shown = SocialTileService.StartShowsLiveTiles && SocialNotificationService.Enabled;
            TileNotificationsPanel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }

        private void TileNotificationsToggle_Toggled(object sender, RoutedEventArgs e)
        {
            LockScreenSendersToggle.IsEnabled = TileNotificationsToggle.IsOn;

            if (_loadingSettings) return;
            SocialTileService.PreviewsEnabled = TileNotificationsToggle.IsOn;

            if (TileNotificationsToggle.IsOn)
            {
                SocialNotificationService.RefreshTileInBackground();
            }
            else
            {
                SocialTileService.Withdraw();
            }
        }

        private void LockScreenSendersToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;
            SocialTileService.LockScreenShowsSenders = LockScreenSendersToggle.IsOn;
            SocialNotificationService.RefreshTileInBackground();
        }

        private void SelectFeedInterval(int minutes)
        {
            ComboBoxItem fallback = null;
            ComboBoxItem match = null;
            foreach (var entry in TileFeedIntervalCombo.Items)
            {
                var item = entry as ComboBoxItem;
                var itemMinutes = SettingsComboTags.IntTagOf(item);
                if (!itemMinutes.HasValue) continue;

                if (itemMinutes.Value == minutes) match = item;
                if (itemMinutes.Value == AppConstants.SocialFeedTileDefaultMinutes) fallback = item;
            }

            TileFeedIntervalCombo.SelectedItem = match ?? fallback;
        }

        private void UpdateTileFeedEnabled()
        {
            TileFeedAvatarsToggle.IsEnabled = TileFeedToggle.IsOn;
            TileFeedIntervalCombo.IsEnabled = TileFeedToggle.IsOn;
        }

        private async void TileFeedToggle_Toggled(object sender, RoutedEventArgs e)
        {
            UpdateTileFeedEnabled();

            if (_loadingSettings) return;

            try
            {
                SocialFeedTileService.Enabled = TileFeedToggle.IsOn;

                if (TileFeedToggle.IsOn)
                {
                    await SocialFeedTileService.ReconcileAsync();
                    SocialFeedTileService.RefreshInBackground();
                }
                else
                {
                    SocialTileService.WithdrawFeed();
                    await SocialFeedTileService.ReconcileAsync();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not apply the local posts tile setting", ex);
            }
        }

        private void TileFeedAvatarsToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingSettings) return;

            SocialFeedTileService.ShowAvatars = TileFeedAvatarsToggle.IsOn;
            SocialFeedTileService.RefreshInBackground();
        }

        private async void TileFeedIntervalCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingSettings) return;

            try
            {
                var minutes = SettingsComboTags.IntTagOf(TileFeedIntervalCombo.SelectedItem as ComboBoxItem);
                if (!minutes.HasValue) return;

                SocialFeedTileService.IntervalMinutes = minutes.Value;
                await SocialFeedTileService.ReconcileAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsNotificationsPage: could not apply the local posts interval", ex);
            }
        }

        private void RefreshTileButton_Click(object sender, RoutedEventArgs e)
        {
            var shell = MainPage.Current;
            if (shell == null) return;

            shell.RefreshLiveTile();
        }

        private void ClearTileButton_Click(object sender, RoutedEventArgs e)
        {
            LiveTileService.TileCleared = true;
            SocialTileService.ClearTile();
            LiveTileService.ClearBadge();
        }

        public void RevealSection(string section)
        {
            _pendingRevealSection = section;
            if (this.IsLoadedNow()) RevealPendingSection();
        }

        private void RevealPendingSection()
        {
            var section = _pendingRevealSection;
            _pendingRevealSection = null;

            switch (section)
            {
                case AppConstants.SettingsSectionNotifications:
                    SettingsSectionReveal.Reveal(PageScrollViewer, NotificationsSection);
                    break;
                case AppConstants.SettingsSectionNotificationFilters:
                    SettingsSectionReveal.Reveal(PageScrollViewer, NotificationFiltersSection);
                    break;
                case AppConstants.SettingsSectionTile:
                    SettingsSectionReveal.Reveal(PageScrollViewer, TileSection);
                    break;
            }
        }
    }
}
