using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using MuxcRefreshContainer = Microsoft.UI.Xaml.Controls.RefreshContainer;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private const double TopTolerance = 4;

        private SocialTimelineWatch _liveWatch;

        private TimelineFeed _liveFeed;

        private bool _liveStarted;

        private bool _windowVisible = true;

        private void AddLiveHandlers(EventHookups handlers)
        {
            handlers.Add(() => SocialTimelineCapture.NoteArrived += OnLiveNote,
                         () => SocialTimelineCapture.NoteArrived -= OnLiveNote)
                    .Add(() => SocialTimelineCapture.Reconnected += OnLiveReconnected,
                         () => SocialTimelineCapture.Reconnected -= OnLiveReconnected)
                    .Add(() => SocialTimelineCapture.EnabledChanged += OnLiveEnabledChanged,
                         () => SocialTimelineCapture.EnabledChanged -= OnLiveEnabledChanged)
                    .Add(() => Window.Current.VisibilityChanged += OnWindowVisibilityChanged,
                         () =>
                         {
                             try
                             {
                                 Window.Current.VisibilityChanged -= OnWindowVisibilityChanged;
                             }
                             catch (Exception ex)
                             {
                                 AppLog.Error("SocialPage: could not remove the visibility handler", ex);
                             }
                         });
        }

        private void StartLive()
        {
            try
            {
                _windowVisible = Window.Current == null || Window.Current.Visible;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not read the window's visibility", ex);
                _windowVisible = true;
            }

            _liveStarted = true;
            UpdateLiveWatch();
            UpdateFilterButton();
        }

        private void StopLive()
        {
            _liveStarted = false;
            if (_liveFeed != null) _liveFeed.FreshSinceLoad = false;
            _liveFeed = null;

            if (_liveWatch == null) return;

            _liveWatch.Dispose();
            _liveWatch = null;
        }

        private TimelineFeed LiveCandidate()
        {
            if (!_liveStarted || !_windowVisible || IsSignedOut || !SocialTimelineCapture.Enabled) return null;

            var feed = TimelineFor(SocialPivot.SelectedItem);
            return feed != null && feed.CanTakePosts ? feed : null;
        }

        private void UpdateLiveWatch()
        {
            var feed = LiveCandidate();
            var channel = feed == null ? null : SocialTimelineChannel.For(feed.Timeline, feed.SourceId, feed.Filter);
            if (channel == null) feed = null;

            var previous = _liveFeed;
            if (previous != null && previous != feed) previous.FreshSinceLoad = false;

            if (feed == null)
            {
                _liveFeed = null;
                if (_liveWatch != null) _liveWatch.Set(null);
                return;
            }

            if (_liveWatch == null) _liveWatch = SocialTimelineCapture.Watch();

            var newlyWatched = previous != feed || !string.Equals(feed.LiveKey, channel.Key, StringComparison.Ordinal);
            feed.LiveKey = channel.Key;
            _liveFeed = feed;
            _liveWatch.Set(channel);

            if (newlyWatched && !feed.FreshSinceLoad) CatchUp(feed);
            feed.FreshSinceLoad = true;
        }

        private void OnLiveNote(object sender, SocialTimelineNoteEventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not show a live note", () =>
            {
                var feed = _liveFeed;
                if (feed == null || !feed.CanTakePosts || !string.Equals(feed.LiveKey, e.Key, StringComparison.Ordinal)) return;

                if (feed.IsCaughtUp && e.Note != null) feed.NewestSeenId = SocialIds.Newest(feed.NewestSeenId, new[] { e.Note.Id });
                AcceptNewNotes(feed, new[] { e.Note });
            });
        }

        private void OnLiveReconnected(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not catch up after a reconnect", () =>
            {
                if (_liveFeed != null) CatchUp(_liveFeed);
            });
        }

        private void OnLiveEnabledChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not apply the live updates switch", () =>
            {
                if (!SocialTimelineCapture.Enabled)
                {
                    foreach (var feed in _timelines) ClearPending(feed);
                }

                UpdateLiveWatch();
            });
        }

        private void OnWindowVisibilityChanged(object sender, VisibilityChangedEventArgs e)
        {
            try
            {
                _windowVisible = e.Visible;
                UpdateLiveWatch();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not follow the window's visibility", ex);
            }
        }

        private async void CatchUp(TimelineFeed feed)
        {
            try
            {
                if (!feed.CanTakePosts || feed.Items.HasDroppedHead) return;

                if (feed.Items.Count == 0 || feed.NewestSeenId == null)
                {
                    await LoadTimelineAsync(feed, true);
                    return;
                }

                var version = feed.Version;
                feed.IsCaughtUp = false;
                var result = await SocialContentService.FetchNewerTimelineAsync(feed.Timeline, feed.SourceId, feed.Filter, feed.NewestSeenId,
                                                                                CancellationToken.None);
                if (version != feed.Version || feed != _liveFeed || result.Status != SocialApiStatus.Ok || result.Value == null) return;

                if (result.Value.IsFullPage)
                {
                    feed.Pending.Clear();
                    feed.PendingGap = true;
                    if (IsAtTop(feed)) ShowNewPosts(feed);
                    else UpdatePill(feed);
                    return;
                }

                feed.NewestSeenId = SocialIds.Newest(feed.NewestSeenId, new[] { result.Value.NewestId });
                feed.IsCaughtUp = true;
                AcceptNewNotes(feed, result.Value.Notes.Reverse().ToList());
            }
            catch (Exception ex)
            {
                AppLog.Error($"SocialPage: {feed.Timeline} catch-up failed", ex);
            }
        }

        private void AcceptNewNotes(TimelineFeed feed, IReadOnlyList<SocialNote> newestFirst)
        {
            var filter = feed.Filter;
            var fresh = newestFirst.Where(note => note != null && filter.Accepts(feed.Timeline, note) && !ContainsNote(feed, note.Id))
                                   .ToList();
            if (fresh.Count == 0) return;

            var kept = SocialWordMuteService.WithoutHardMuted(fresh);
            if (kept.Count == 0) return;

            if (feed.Items.HasDroppedHead)
            {
                feed.Pending.Clear();
                feed.PendingGap = true;
                UpdatePill(feed);
                return;
            }

            if (feed.Pending.Count == 0 && !feed.PendingGap && IsAtTop(feed))
            {
                InsertAtTop(feed, kept);
                return;
            }

            feed.Pending.InsertRange(0, kept);
            if (feed.Pending.Count > MemoryService.FeedCap)
            {
                feed.Pending.Clear();
                feed.PendingGap = true;
            }
            UpdatePill(feed);
        }

        private bool ContainsNote(TimelineFeed feed, string noteId)
        {
            if (string.IsNullOrEmpty(noteId)) return false;

            return feed.Items.Any(item => string.Equals(item.PagingId, noteId, StringComparison.Ordinal)
                                          || string.Equals(item.Note.Id, noteId, StringComparison.Ordinal))
                   || feed.Pending.Any(note => string.Equals(note.Id, noteId, StringComparison.Ordinal));
        }

        private void InsertAtTop(TimelineFeed feed, IReadOnlyList<SocialNote> newestFirst)
        {
            var items = SocialNoteItem.CreateAll(newestFirst, SocialContentService.CachedEmojiMap, false)
                                      .Where(item => !item.IsGone && !SocialNoteItem.IsHiddenPerson(item, null))
                                      .ToList();
            if (items.Count == 0) return;

            var panel = feed.List.ItemsPanelRoot as ItemsStackPanel;
            if (panel != null) panel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset;

            feed.Items.InsertNewest(items, StaysAbove);
            if (feed.State != FeedState.Ready) SetTimelineState(feed, FeedState.Ready);

            if (panel != null)
            {
                Dispatcher.RunGuarded(CoreDispatcherPriority.Low, "SocialPage: could not restore the list's scroll mode",
                                      () => panel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepItemsInView);
            }
        }

        private static bool StaysAbove(SocialNoteItem shown, SocialNoteItem arriving)
        {
            return shown.IsMine && SocialIds.IsNewer(shown.PagingId, arriving.PagingId);
        }

        private void ShowNewPosts(TimelineFeed feed)
        {
            if (feed.PendingGap || feed.Items.HasDroppedHead)
            {
                ClearPending(feed);
                if (!TryRequestRefresh(feed.Refresh)) LoadTimeline(feed);
                return;
            }

            var pending = feed.Pending.ToList();
            ClearPending(feed);
            if (pending.Count == 0) return;

            if (IsAtTop(feed))
            {
                InsertAtTop(feed, pending);
                return;
            }

            var items = SocialNoteItem.CreateAll(pending, SocialContentService.CachedEmojiMap, false)
                                      .Where(item => !item.IsGone && !SocialNoteItem.IsHiddenPerson(item, null))
                                      .ToList();
            feed.Items.InsertNewest(items, StaysAbove);
            ScrollToTop(feed.List);
        }

        private void ClearPending(TimelineFeed feed)
        {
            feed.Pending.Clear();
            feed.PendingGap = false;
            UpdatePill(feed);
        }

        private static bool IsAtTop(TimelineFeed feed)
        {
            var scroller = feed.Scroller;
            return scroller == null || scroller.VerticalOffset <= TopTolerance;
        }

        private void AddNewPostsPill(TimelineFeed feed, MuxcRefreshContainer container)
        {
            var grid = container.Parent as Grid;
            if (grid == null) return;

            var text = new TextBlock { Style = (Style)Resources["SocialNewPostsPillTextStyle"] };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            PanelGap.SetItems(content, 8);
            content.Children.Add(new FontIcon { Glyph = "", FontSize = 16, IsTextScaleFactorEnabled = false });
            content.Children.Add(text);

            var pill = new Button
            {
                Style = (Style)Resources["SocialNewPostsPillStyle"],
                Content = content,
                Visibility = Visibility.Collapsed,
                Tag = feed
            };
            if (ApiContracts.Has1809) SetSquareCorners(pill);
            pill.Click += NewPostsPill_Click;

            Grid.SetRow(pill, 1);
            Canvas.SetZIndex(pill, 1);
            grid.Children.Add(pill);

            feed.Pill = pill;
            feed.PillText = text;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetSquareCorners(Control control)
        {
            control.CornerRadius = new CornerRadius(0);
        }

        private static void UpdatePill(TimelineFeed feed)
        {
            if (feed.Pill == null) return;

            var count = feed.Pending.Count;
            var show = feed.PendingGap || count > 0;
            feed.Pill.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;

            var label = feed.PendingGap
                        ? LocalizedStrings.Get("SocialNewPostsPill")
                        : count == 1
                          ? LocalizedStrings.Get("SocialNewPostsPillOne")
                          : LocalizedStrings.Format("SocialNewPostsPillFormat", count);
            feed.PillText.Text = label;
            AutomationProperties.SetName(feed.Pill, label);
        }

        private void NewPostsPill_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var feed = (sender as FrameworkElement)?.Tag as TimelineFeed;
                if (feed != null) ShowNewPosts(feed);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not show the new posts", ex);
            }
        }

        private void TimelineList_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var feed = _timelines.FirstOrDefault(candidate => ReferenceEquals(candidate.List, sender));
                if (feed == null) return;

                var scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(feed.List);
                if (scroller == null || ReferenceEquals(scroller, feed.Scroller)) return;

                if (feed.Scroller != null) feed.Scroller.ViewChanged -= TimelineScroller_ViewChanged;
                feed.Scroller = scroller;
                scroller.ViewChanged += TimelineScroller_ViewChanged;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not follow a timeline's scrolling", ex);
            }
        }

        private void TimelineScroller_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            try
            {
                if (e.IsIntermediate) return;

                var feed = _liveFeed;
                if (feed == null || !ReferenceEquals(feed.Scroller, sender)) return;
                if ((feed.Pending.Count > 0 || feed.PendingGap) && IsAtTop(feed)) ShowNewPosts(feed);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not show new posts at the top", ex);
            }
        }
    }
}
