using System;
using System.Linq;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private TimelineFeed _filterFeed;

        private bool _applyingFilterSwitches;

        private void UpdateFilterButton()
        {
            var feed = TimelineFor(SocialPivot.SelectedItem);
            if (feed == null)
            {
                TimelineFilterButton.Visibility = Visibility.Collapsed;
                ShowPhoneFilter(false, false, false, null);
                return;
            }

            var options = SocialTimelineFilter.OptionsFor(feed.Timeline);
            var active = options.Count > 0 && !feed.Filter.IsDefaultFor(feed.Timeline);
            var name = active ? LocalizedStrings.Get("SocialTimelineFilterActiveName") : LocalizedStrings.Get("SocialTimelineFilterName");

            TimelineFilterButton.Visibility = Visibility.Visible;
            TimelineFilterButton.IsEnabled = options.Count > 0;
            TimelineFilterGlyph.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
            TimelineFilterActiveGlyph.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(TimelineFilterButton, name);
            ToolTipService.SetToolTip(TimelineFilterButton, name);
            ShowPhoneFilter(true, options.Count > 0, active, name);
        }

        private void TimelineFilterFlyout_Opening(object sender, object e)
        {
            try
            {
                TimelineFilterPanel.Children.Clear();

                var feed = TimelineFor(SocialPivot.SelectedItem);
                _filterFeed = feed;
                if (feed == null) return;

                var title = feed.PivotItem.Header as string ?? "";
                TimelineFilterTitle.Text = LocalizedStrings.Format("SocialTimelineFilterHeaderFormat", title);

                var filter = feed.Filter;
                _applyingFilterSwitches = true;
                try
                {
                    var toggles = SocialTimelineFilter.OptionsFor(feed.Timeline).Select(option => new ToggleSwitch
                    {
                        Header = LocalizedStrings.Get("SocialTimelineFilter" + option),
                        IsOn = filter.Has(option),
                        Tag = option
                    });
                    foreach (var toggle in toggles)
                    {
                        toggle.Toggled += TimelineFilterSwitch_Toggled;
                        TimelineFilterPanel.Children.Add(toggle);
                    }
                }
                finally
                {
                    _applyingFilterSwitches = false;
                }

                TimelineFilterNote.Visibility = SocialTimelineFilter.Supports(feed.Timeline, SocialTimelineOption.Replies)
                                                && SocialTimelineFilter.Supports(feed.Timeline, SocialTimelineOption.MediaOnly)
                                                ? Visibility.Visible
                                                : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not build the filter flyout", ex);
            }
        }

        private void TimelineFilterSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_applyingFilterSwitches) return;

                var toggle = sender as ToggleSwitch;
                var feed = _filterFeed;
                if (toggle == null || feed == null || !(toggle.Tag is SocialTimelineOption)) return;

                var option = (SocialTimelineOption)toggle.Tag;
                var filter = feed.Filter.With(option, toggle.IsOn);
                SocialTimelineFilter.Save(feed.Timeline, filter);

                _applyingFilterSwitches = true;
                try
                {
                    foreach (var other in TimelineFilterPanel.Children.OfType<ToggleSwitch>().Where(other => other.Tag is SocialTimelineOption))
                    {
                        var on = filter.Has((SocialTimelineOption)other.Tag);
                        if (other.IsOn != on) other.IsOn = on;
                    }
                }
                finally
                {
                    _applyingFilterSwitches = false;
                }

                UpdateFilterButton();
                foreach (var sameKind in _timelines.Where(candidate => candidate.Timeline == feed.Timeline && candidate.Requested))
                {
                    LoadTimeline(sameKind);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not apply a timeline filter", ex);
            }
        }
    }
}
