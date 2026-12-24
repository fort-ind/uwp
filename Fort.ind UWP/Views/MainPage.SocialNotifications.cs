using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage : Page
    {
        private void AddSignInAgainHandlers(EventHookups handlers)
        {
            handlers.Add(() => SocialNotificationService.NeedsSignInAgainChanged += OnNeedsSignInAgainChanged,
                         () => SocialNotificationService.NeedsSignInAgainChanged -= OnNeedsSignInAgainChanged)
                    .Add(() => SocialPermissions.Changed += OnNeedsSignInAgainChanged,
                         () => SocialPermissions.Changed -= OnNeedsSignInAgainChanged)
                    .Add(() => ProfileService.AuthStateChanged += OnSignInAgainAuthChanged,
                         () => ProfileService.AuthStateChanged -= OnSignInAgainAuthChanged)
                    .Add(() => SocialNotificationService.UnreadChanged += OnNotificationsUnreadChanged,
                         () => SocialNotificationService.UnreadChanged -= OnNotificationsUnreadChanged,
                         UpdateSocialNavItem);
        }

        private void OnNotificationsUnreadChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("MainPage: could not update the Social nav item", UpdateSocialNavItem);
        }

        private void UpdateSocialNavItem()
        {
            var count = SocialNotificationService.UnreadCount;
            var name = LocalizedStrings.Get("MainSocial/Content");
            var label = count > 0 ? LocalizedStrings.Format("UnreadLabelFormat", name, UnreadText.Short(count)) : name;

            _socialItem.Content = label;
            ToolTipService.SetToolTip(_socialItem, label);
            AutomationProperties.SetName(_socialItem, count > 0 ? LocalizedStrings.Format("UnreadAutomationFormat", name, count) : name);
        }

        private void OnSignInAgainAuthChanged(object sender, bool isSignedIn)
        {
            OnNeedsSignInAgainChanged(sender, EventArgs.Empty);
        }

        private void OnNeedsSignInAgainChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("MainPage: sign-in-again banner update failed", UpdateSignInAgainInfoBar);
        }

        private void UpdateSignInAgainInfoBar()
        {
            var signedIn = ProfileService.CurrentUser != null;
            var needed = signedIn
                         && SocialNotificationService.NeedsSignInAgain
                         && SocialNotificationService.Enabled
                         && !SocialNotificationService.SignInAgainDismissed;

            var writeNeeded = signedIn
                              && !needed
                              && !SocialPermissions.HasAllPosting
                              && !IsWriteSignInDismissed();

            var accountNeeded = signedIn
                                && !needed
                                && !writeNeeded
                                && !SocialPermissions.HasAccountLists
                                && !IsSignInBannerDismissed(AppConstants.SettingSocialAccountSignInDismissed);

            if (needed && SocialPermissionInfoBar == null) FindName(nameof(SocialPermissionInfoBar));
            if (writeNeeded && SocialWritePermissionInfoBar == null) FindName(nameof(SocialWritePermissionInfoBar));
            if (accountNeeded && SocialAccountPermissionInfoBar == null) FindName(nameof(SocialAccountPermissionInfoBar));

            if (SocialPermissionInfoBar != null) SocialPermissionInfoBar.IsOpen = needed;
            if (SocialWritePermissionInfoBar != null) SocialWritePermissionInfoBar.IsOpen = writeNeeded;
            if (SocialAccountPermissionInfoBar != null) SocialAccountPermissionInfoBar.IsOpen = accountNeeded;
        }

        private static bool IsWriteSignInDismissed()
        {
            return IsSignInBannerDismissed(AppConstants.SettingSocialWriteSignInDismissed);
        }

        private static bool IsSignInBannerDismissed(string key)
        {
            var account = SocialContentService.CurrentAccountId();
            return account != null && string.Equals(AppSettings.ReadString(key, null), account, StringComparison.Ordinal);
        }

        private void SocialPermissionInfoBar_CloseButtonClick(Microsoft.UI.Xaml.Controls.InfoBar sender, object args)
        {
            SocialNotificationService.DismissSignInAgain();
        }

        private void SocialWritePermissionInfoBar_CloseButtonClick(Microsoft.UI.Xaml.Controls.InfoBar sender, object args)
        {
            RememberSignInBannerDismissed(AppConstants.SettingSocialWriteSignInDismissed);
        }

        private void SocialAccountPermissionInfoBar_CloseButtonClick(Microsoft.UI.Xaml.Controls.InfoBar sender, object args)
        {
            RememberSignInBannerDismissed(AppConstants.SettingSocialAccountSignInDismissed);
        }

        private static void RememberSignInBannerDismissed(string key)
        {
            var account = SocialContentService.CurrentAccountId();
            if (account != null) AppSettings.Write(key, account);
        }

        private void SocialPermissionSignInButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ShowSignIn();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open sign-in from the banner", ex);
            }
        }

        internal void ShowSignIn()
        {
            NavigateToTag(AppConstants.NavigationProfile);

            if (ContentFrame.Content is ProfilePage)
            {
                ContentFrame.NavigateDeeper(typeof(LoginPage));
            }
        }
    }
}
