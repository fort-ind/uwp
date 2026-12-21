using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class LoginPage : Page
    {
        private readonly EventHookups _handlers = new EventHookups();

        public LoginPage()
        {
            this.InitializeComponent();
            _handlers.Add(() => MisskeyAuthService.ReplyLost += OnReplyLost,
                          () => MisskeyAuthService.ReplyLost -= OnReplyLost)
                     .Add(() => MisskeyAuthService.Checked += OnSignInChecked,
                          () => MisskeyAuthService.Checked -= OnSignInChecked)
                     .Add(() => ProfileService.SignedIn += OnSignedIn,
                          () => ProfileService.SignedIn -= OnSignedIn);
            if (DeviceKind.IsPhone) ShowPhoneLayout();
        }

        private void LoginPage_Loaded(object sender, RoutedEventArgs e)
        {
            _handlers.Attach();
            if (DeviceKind.IsPhone)
            {
                StartPhoneSignIn();
                return;
            }

            try
            {
                if (!AppSettings.Contains(AppConstants.SettingHasSeenSkipSignInTip))
                {
                    AppSettings.Write(AppConstants.SettingHasSeenSkipSignInTip, true);
                    SkipHintTip.IsOpen = true;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("LoginPage: skip-hint tip failed", ex);
            }
        }

        private void LoginPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
            KeepDisplayOn(false);
        }

        private async void SignInButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ErrorText.Visibility = Visibility.Collapsed;
                ShowLoading(true);

                var result = await ProfileService.LoginWithMisskeyAsync();

                if (Frame == null || Frame.Content != this) return;

                if (result.Success)
                {
                    GoBackToProfile();
                }
                else
                {
                    ShowError(result.Message);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SignInButton_Click error", ex);
                ShowError(LocalizedStrings.Get("LoginErrorGeneric"));
            }
            finally
            {
                ShowLoading(false);
            }
        }

        private void CancelSignInButton_Click(object sender, RoutedEventArgs e)
        {
            MisskeyAuthService.CancelPendingSignIn();
        }

        private void SkipButton_Click(object sender, RoutedEventArgs e)
        {
            GoBackToProfile();
            if (DeviceKind.IsPhone) MisskeyAuthService.CancelPendingSignIn();
        }

        private void OnSignedIn(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("LoginPage: could not leave after signing in", () =>
            {
                if (Frame != null && Frame.Content == this) GoBackToProfile();
            });
        }

        private void GoBackToProfile()
        {
            if (Frame == null) return;

            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
            else
            {
                Frame.Navigate(typeof(ProfilePage));
            }
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;

            AutomationHelper.AnnounceLiveRegion(ErrorText);
        }

        private void ShowLoading(bool show)
        {
            LoadingOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            SignInButton.IsEnabled = !show;
            SkipButton.IsEnabled = !show;

            if (show)
            {
                AutomationHelper.AnnounceLiveRegion(WaitingText);
            }
        }
    }
}
