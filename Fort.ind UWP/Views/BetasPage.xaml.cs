using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class BetasPage : Page, IShellContentPage, IReleasablePage
    {
        private bool _loadingLabs;

        public BetasPage()
        {
            this.InitializeComponent();

            Loaded += BetasPage_Loaded;
        }

        public Control ContentRegion
        {
            get { return PageScrollViewer; }
        }

        public void Release()
        {
            WebhookManager.Release();
        }

        private void BetasPage_Loaded(object sender, RoutedEventArgs e)
        {
            _loadingLabs = true;
            try
            {
                LabChatToggle.IsOn = LabsService.ChatEnabled;
                LabWebhooksToggle.IsOn = LabsService.WebhooksEnabled;
                ShowWebhooks(LabsService.WebhooksEnabled);
            }
            catch (Exception ex)
            {
                AppLog.Error("BetasPage: could not load the labs state", ex);
            }
            finally
            {
                _loadingLabs = false;
            }
        }

        private void LabChatToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingLabs) return;

            try
            {
                LabsService.SetChatEnabled(LabChatToggle.IsOn);
            }
            catch (Exception ex)
            {
                AppLog.Error("BetasPage: could not apply the chat lab", ex);
            }
        }

        private void LabWebhooksToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loadingLabs) return;

            try
            {
                LabsService.SetWebhooksEnabled(LabWebhooksToggle.IsOn);
                ShowWebhooks(LabWebhooksToggle.IsOn);
            }
            catch (Exception ex)
            {
                AppLog.Error("BetasPage: could not apply the webhooks lab", ex);
            }
        }

        private void ShowWebhooks(bool shown)
        {
            if (shown)
            {
                WebhookManager.Show();
            }
            else
            {
                WebhookManager.Hide();
            }
        }
    }
}
