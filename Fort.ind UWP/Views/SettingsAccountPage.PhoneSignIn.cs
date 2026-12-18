using System;
using System.Threading.Tasks;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public sealed partial class SettingsAccountPage
    {
        private bool _openingPhoneApproval;

        private async void PhoneSignInContinueButton_Click(object sender, RoutedEventArgs e)
        {
            await OpenPhoneApprovalAsync();
        }

        private async void PhoneSignInCodeBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter) return;

            e.Handled = true;
            await OpenPhoneApprovalAsync();
        }

        private async Task OpenPhoneApprovalAsync()
        {
            if (_openingPhoneApproval) return;

            _openingPhoneApproval = true;
            try
            {
                PhoneSignInErrorText.Visibility = Visibility.Collapsed;
                PhoneSignInNextStep.Visibility = Visibility.Collapsed;

                string code;
                if (!PhoneSignInCode.TryParse(PhoneSignInCodeBox.Text, out code))
                {
                    PhoneSignInCodeBox.Focus(FocusState.Programmatic);
                    ShowPhoneSignInStatus(PhoneSignInErrorText, LocalizedStrings.Get("PhoneSignInCodeInvalid"));
                    return;
                }

                PhoneSignInCodeBox.Text = PhoneSignInCode.Format(code);

                if (await WebLauncher.LaunchAsync(MisskeyAuthService.PhoneApprovalLink(code).AbsoluteUri))
                {
                    ShowPhoneSignInStatus(PhoneSignInNextStep, PhoneSignInNextStep.Text);
                }
                else
                {
                    ShowPhoneSignInStatus(PhoneSignInErrorText, LocalizedStrings.Get("SignInErrorBrowserLaunch"));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsAccountPage: could not open the phone's approval page", ex);
                ShowPhoneSignInStatus(PhoneSignInErrorText, LocalizedStrings.Get("SignInErrorBrowserLaunch"));
            }
            finally
            {
                _openingPhoneApproval = false;
            }
        }

        private static void ShowPhoneSignInStatus(TextBlock target, string message)
        {
            target.Text = message;
            target.Visibility = Visibility.Visible;
            AutomationHelper.AnnounceLiveRegion(target);
        }
    }
}
