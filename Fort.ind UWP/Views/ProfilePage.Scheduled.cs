using System;
using System.Threading;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class ProfilePage
    {
        private const double ScheduledLabelMinWidth = 350;

        private int _scheduledCountVersion;

        private int? _scheduledCount;

        private bool _scheduledIsCompact;

        private void AddScheduledHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialScheduleService.Changed += OnScheduledChanged,
                         () => SocialScheduleService.Changed -= OnScheduledChanged);
        }

        private void OnScheduledChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("ProfilePage: could not refresh the scheduled count", () =>
            {
                if (!_released) RefreshScheduledCount();
            });
        }

        private async void RefreshScheduledCount()
        {
            try
            {
                var version = ++_scheduledCountVersion;
                ShowScheduledCount(null);

                if (ProfileService.CurrentUser == null || !SocialPermissions.Has(SocialPermissions.ReadNotesSchedule)) return;

                var result = await SocialScheduleService.FetchAsync(CancellationToken.None);
                if (_released || version != _scheduledCountVersion) return;

                if (result.Status == SocialApiStatus.Ok) ShowScheduledCount(result.Value.Count);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfilePage: could not count the scheduled notes", ex);
            }
        }

        private void FitScheduledButton(double width)
        {
            var compact = width < ScheduledLabelMinWidth;
            if (compact == _scheduledIsCompact) return;

            _scheduledIsCompact = compact;
            ShowScheduledCount(_scheduledCount);
        }

        private void ShowScheduledCount(int? count)
        {
            _scheduledCount = count;

            var label = count.HasValue && count.Value > 0
                        ? LocalizedStrings.Format("SocialProfileScheduledCountFormat", count.Value)
                        : LocalizedStrings.Get("SocialProfileScheduledButtonContent");

            var limit = SocialPolicies.Current.ScheduledNoteMax;
            var detail = count.HasValue && count.Value > 0 && limit.HasValue
                         ? LocalizedStrings.Format("SocialProfileScheduledCountOfFormat", count.Value, limit.Value)
                         : null;

            ScheduledButton.Content = _scheduledIsCompact ? CompactScheduledContent(count) : label;
            ToolTipService.SetToolTip(ScheduledButton, detail ?? (_scheduledIsCompact ? label : null));
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(ScheduledButton, detail ?? label);
        }

        private static object CompactScheduledContent(int? count)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            PanelGap.SetItems(content, 8);
            content.Children.Add(new FontIcon { Glyph = "\uE787", FontSize = 16, IsTextScaleFactorEnabled = false });
            if (count.HasValue && count.Value > 0) content.Children.Add(new TextBlock { Text = CountText.Format(count.Value) });
            return content;
        }

        private void ScheduledButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var account = SocialContentService.CurrentAccountId();
                if (account == null || Frame == null) return;

                Frame.NavigateDeeper(typeof(SocialScheduledPage), new SocialScheduledArgs(account));
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfilePage: could not open the scheduled notes", ex);
            }
        }
    }
}
