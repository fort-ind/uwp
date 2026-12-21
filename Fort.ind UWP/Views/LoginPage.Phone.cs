using System;
using Windows.Globalization.DateTimeFormatting;
using Windows.Graphics.Display;
using Windows.System.Display;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;

namespace Fort.ind_UWP
{
    public sealed partial class LoginPage
    {
        private const double PhoneQrMaximumSize = 280;

        private MisskeySignIn _phoneSignIn;

        private QrCode _phoneQrCode;

        private DisplayRequest _displayRequest;

        private bool _displayRequestActive;

        private void ShowPhoneLayout()
        {
            LoginIcon.Visibility = Visibility.Collapsed;
            LoginTitle.Visibility = Visibility.Collapsed;
            BrowserPanel.Visibility = Visibility.Collapsed;
            PhonePanel.Visibility = Visibility.Visible;
        }

        private async void StartPhoneSignIn(string notice = null)
        {
            MisskeySignIn signIn = null;
            try
            {
                signIn = MisskeyAuthService.BeginPhoneSignIn();
                _phoneSignIn = signIn;
                ShowPhoneCode(PhoneSignInCode.FromSession(signIn.Session));
                if (notice != null) ShowPhoneNotice(notice, false);
                ShowLostReplyNotice();

                var result = await ProfileService.WaitForSignInAsync(signIn);
                if (!IsShowing(signIn)) return;

                if (result.Success)
                {
                    GoBackToProfile();
                }
                else if (result.CodeSpent)
                {
                    StartPhoneSignIn(result.Message + Environment.NewLine + LocalizedStrings.Get("PhoneLoginNewCodeShown"));
                }
                else
                {
                    ShowPhoneError(result.Message);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("LoginPage: phone sign-in failed", ex);
                if (signIn == null || IsShowing(signIn)) ShowPhoneError(LocalizedStrings.Get("LoginErrorGeneric"));
            }
        }

        private bool IsShowing(MisskeySignIn signIn)
        {
            return ReferenceEquals(signIn, _phoneSignIn) && Frame != null && Frame.Content == this;
        }

        private void ShowPhoneCode(string code)
        {
            _phoneQrCode = QrCode.Encode(MisskeyAuthService.PhoneApprovalLink(code).AbsoluteUri);
            DrawPhoneQrCode();

            PhoneCodeText.Text = PhoneSignInCode.Format(code);
            AutomationProperties.SetName(PhoneCodeText, PhoneSignInCode.ToSpeech(code));

            PhoneNoticePanel.Visibility = Visibility.Collapsed;
            PhoneRetryPanel.Visibility = Visibility.Collapsed;
            PhoneCodePanel.Visibility = Visibility.Visible;
            PhoneCheckedText.Text = LocalizedStrings.Get("PhoneLoginFirstCheck");
            PhoneProgressBar.IsIndeterminate = true;
            KeepDisplayOn(true);
        }

        private void ShowPhoneNotice(string message, bool offerNewCode)
        {
            PhoneNoticeText.Text = message;
            PhoneNewCodeButton.Visibility = offerNewCode ? Visibility.Visible : Visibility.Collapsed;
            PhoneNoticePanel.Visibility = Visibility.Visible;
            PageScrollViewer.ChangeView(null, 0, null);
            AutomationHelper.AnnounceLiveRegion(PhoneNoticeText);
        }

        private void ShowLostReplyNotice()
        {
            if (_phoneSignIn == null || !MisskeyAuthService.IsReplyLost(_phoneSignIn.Session)) return;

            ShowPhoneNotice(LocalizedStrings.Get("PhoneLoginReplyLost"), true);
        }

        private void OnReplyLost(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("LoginPage: could not show the lost-reply notice", ShowLostReplyNotice);
        }

        private void OnSignInChecked(object sender, SignInCheck e)
        {
            Dispatcher.RunGuarded("LoginPage: could not show the last check", () =>
            {
                if (_phoneSignIn == null || !string.Equals(_phoneSignIn.Session, e.Session, StringComparison.Ordinal)) return;

                PhoneCheckedText.Text = LocalizedStrings.Format(e.IsAnswered ? "PhoneLoginCheckedFormat" : "PhoneLoginCheckFailedFormat",
                                                                DateTimeFormatter.LongTime.Format(DateTimeOffset.Now));
            });
        }

        private void PhoneNewCodeButton_Click(object sender, RoutedEventArgs e)
        {
            _phoneSignIn = null;
            MisskeyAuthService.CancelPendingSignIn();
            StartPhoneSignIn();
        }

        private void ShowPhoneError(string message)
        {
            KeepDisplayOn(false);
            PhoneProgressBar.IsIndeterminate = false;
            PhoneCodePanel.Visibility = Visibility.Collapsed;
            PhoneRetryPanel.Visibility = Visibility.Visible;
            PhoneErrorText.Text = message;
            AutomationHelper.AnnounceLiveRegion(PhoneErrorText);
        }

        private void PhoneRetryButton_Click(object sender, RoutedEventArgs e)
        {
            StartPhoneSignIn();
        }

        private void PhonePanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            try
            {
                if (!e.NewSize.Width.Equals(e.PreviousSize.Width)) DrawPhoneQrCode();
            }
            catch (Exception ex)
            {
                AppLog.Error("LoginPage: could not resize the QR code", ex);
            }
        }

        private void DrawPhoneQrCode()
        {
            var available = Math.Min(PhonePanel.ActualWidth, PhoneQrMaximumSize);
            if (_phoneQrCode == null || available <= 0) return;

            var scale = DisplayInformation.GetForCurrentView().RawPixelsPerViewPixel;
            var pixelsPerModule = Math.Max(1, (int)(available * scale / _phoneQrCode.SizeWithQuietZone));
            var width = _phoneQrCode.SizeWithQuietZone * pixelsPerModule;

            PhoneQrImage.Source = BlurhashImage.CreateBitmap(_phoneQrCode.ToPixels(pixelsPerModule), width, width);
            PhoneQrImage.Width = width / scale;
            PhoneQrImage.Height = width / scale;
        }

        private void KeepDisplayOn(bool active)
        {
            try
            {
                if (active == _displayRequestActive) return;

                if (_displayRequest == null) _displayRequest = new DisplayRequest();

                if (active)
                {
                    _displayRequest.RequestActive();
                }
                else
                {
                    _displayRequest.RequestRelease();
                }

                _displayRequestActive = active;
            }
            catch (Exception ex)
            {
                AppLog.Error("LoginPage: display request failed", ex);
            }
        }
    }
}
