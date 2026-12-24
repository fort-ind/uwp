using System;
using Windows.Globalization.DateTimeFormatting;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage
    {
        private DispatcherTimer _scheduledInfoTimer;

        private void AddScheduledHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialScheduleService.Scheduled += OnNoteScheduled,
                         () =>
                         {
                             SocialScheduleService.Scheduled -= OnNoteScheduled;
                             StopScheduledInfoTimer();
                         });
        }

        private void OnNoteScheduled(object sender, DateTimeOffset when)
        {
            Dispatcher.RunGuarded("MainPage: could not show the scheduled note banner", () => ShowScheduledInfoBar(when));
        }

        private void ShowScheduledInfoBar(DateTimeOffset when)
        {
            if (SocialScheduledInfoBar == null) FindName(nameof(SocialScheduledInfoBar));

            var formatter = new DateTimeFormatter("shortdate shorttime");
            SocialScheduledInfoBar.Message = LocalizedStrings.Format("SocialScheduledInfoBarMessageFormat", formatter.Format(when));
            SocialScheduledInfoBar.IsOpen = true;

            StopScheduledInfoTimer();
            _scheduledInfoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(AppConstants.SocialScheduledInfoBarSeconds) };
            _scheduledInfoTimer.Tick += ScheduledInfoTimer_Tick;
            _scheduledInfoTimer.Start();
        }

        private void ScheduledInfoTimer_Tick(object sender, object e)
        {
            StopScheduledInfoTimer();
            SocialScheduledInfoBar.IsOpen = false;
        }

        private void StopScheduledInfoTimer()
        {
            var timer = _scheduledInfoTimer;
            if (timer == null) return;

            timer.Stop();
            timer.Tick -= ScheduledInfoTimer_Tick;
            _scheduledInfoTimer = null;
        }

        private void SocialScheduledInfoBar_Closed(Microsoft.UI.Xaml.Controls.InfoBar sender,
                                                   Microsoft.UI.Xaml.Controls.InfoBarClosedEventArgs args)
        {
            StopScheduledInfoTimer();
        }

        private void SocialScheduledViewButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                SocialScheduledInfoBar.IsOpen = false;

                var account = SocialContentService.CurrentAccountId();
                if (account == null) return;

                NavigateToTag(AppConstants.NavigationProfile);

                if (ContentFrame.Content is ProfilePage)
                {
                    ContentFrame.NavigateDeeper(typeof(SocialScheduledPage), new SocialScheduledArgs(account));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the scheduled notes from the banner", ex);
            }
        }
    }
}
