using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPagingFooter : UserControl
    {
        public SocialPagingFooter()
        {
            this.InitializeComponent();
        }

        public event EventHandler RetryRequested;

        public void Show(bool loading, bool failed)
        {
            var showFailed = failed && !loading;
            var wasFailed = FailedPanel.IsShown();

            LoadingBar.IsIndeterminate = loading;
            LoadingBar.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
            FailedPanel.Visibility = showFailed ? Visibility.Visible : Visibility.Collapsed;
            Visibility = loading || showFailed ? Visibility.Visible : Visibility.Collapsed;

            if (showFailed && !wasFailed) AutomationHelper.AnnounceLiveRegion(FailedText);
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RetryRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPagingFooter: Retry failed", ex);
            }
        }
    }
}
