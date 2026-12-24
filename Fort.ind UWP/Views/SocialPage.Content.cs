using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Xaml.Interactivity;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using MuxcInfoBar = Microsoft.UI.Xaml.Controls.InfoBar;
using MuxcRefreshContainer = Microsoft.UI.Xaml.Controls.RefreshContainer;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private sealed class FeedView
        {
            public FeedView(ListRefresh refresh, SocialLoadingIndicator ring, StackPanel panel, FontIcon glyph, TextBlock text, Button button)
            {
                Refresh = refresh;
                Ring = ring;
                Panel = panel;
                Glyph = glyph;
                Text = text;
                Button = button;
            }

            public ListRefresh Refresh { get; }

            public SocialLoadingIndicator Ring { get; }

            public StackPanel Panel { get; }

            public FontIcon Glyph { get; }

            public TextBlock Text { get; }

            public Button Button { get; }
        }

        private FeedView _notificationsView;

        private FeedView _mentionsView;

        private void EnsureContent(object pivotItem)
        {
            if (pivotItem == NotificationsPivotItem)
            {
                BuildNotifications();
                return;
            }

            var feed = TimelineFor(pivotItem);
            if (feed == null || feed.View != null) return;

            BuildTimeline(feed);
        }

        private void BuildTimeline(TimelineFeed feed)
        {
            Func<Task<bool>> refreshAsync = () => LoadTimelineAsync(feed, true);
            FeedView view;
            if (feed == _forYou)
            {
                FindName(nameof(ForYouContent));
                view = CreateView(ForYouList, ForYouRefreshContainer, ForYouRefreshFailedInfoBar, refreshAsync, ForYouLoadingRing,
                                  ForYouStatePanel, ForYouStateGlyph, ForYouStateText, ForYouStateButton);
            }
            else if (feed == _following)
            {
                FindName(nameof(FollowingContent));
                view = CreateView(FollowingList, FollowingRefreshContainer, FollowingRefreshFailedInfoBar, refreshAsync, FollowingLoadingRing,
                                  FollowingStatePanel, FollowingStateGlyph, FollowingStateText, FollowingStateButton);
            }
            else if (feed == _local)
            {
                FindName(nameof(LocalContent));
                view = CreateView(LocalList, LocalRefreshContainer, LocalRefreshFailedInfoBar, refreshAsync, LocalLoadingRing,
                                  LocalStatePanel, LocalStateGlyph, LocalStateText, LocalStateButton);
            }
            else if (feed == _social)
            {
                FindName(nameof(HybridContent));
                view = CreateView(HybridList, HybridRefreshContainer, HybridRefreshFailedInfoBar, refreshAsync, HybridLoadingRing,
                                  HybridStatePanel, HybridStateGlyph, HybridStateText, HybridStateButton);
            }
            else if (feed == _global)
            {
                FindName(nameof(GlobalContent));
                view = CreateView(GlobalList, GlobalRefreshContainer, GlobalRefreshFailedInfoBar, refreshAsync, GlobalLoadingRing,
                                  GlobalStatePanel, GlobalStateGlyph, GlobalStateText, GlobalStateButton);
            }
            else
            {
                FindName(nameof(CollectionsContent));
                ApplyCollectionKind(_collectionKind);
                view = CreateView(CollectionsList, CollectionsRefreshContainer, CollectionsRefreshFailedInfoBar, refreshAsync, CollectionsLoadingRing,
                                  CollectionsStatePanel, CollectionsStateGlyph, CollectionsStateText, CollectionsStateButton);
            }

            feed.View = view;
            feed.List.ItemsSource = feed.Items;
            AddNewPostsPill(feed, feed.Refresh.Container);
            feed.List.Loaded += TimelineList_Loaded;
        }

        private void BuildNotifications()
        {
            if (_notificationsView != null) return;

            FindName(nameof(NotificationsContent));
            ApplyNotificationsTab(_showingMentions);

            _mentionsView = CreateView(MentionsList, MentionsRefreshContainer, MentionsRefreshFailedInfoBar, () => LoadMentionsAsync(true),
                                       MentionsLoadingRing, MentionsStatePanel, MentionsStateGlyph, MentionsStateText, MentionsStateButton);
            _notificationsView = CreateView(NotificationsList, NotificationsRefreshContainer, NotificationsRefreshFailedInfoBar,
                                            () => LoadNotificationsAsync(true), NotificationsLoadingRing, NotificationsStatePanel,
                                            NotificationsStateGlyph, NotificationsStateText, NotificationsStateButton);
            NotificationsList.ItemsSource = _notifications;
            MentionsList.ItemsSource = _mentions;
        }

        private FeedView CreateView(ListView list, MuxcRefreshContainer container, MuxcInfoBar failedBar, Func<Task<bool>> refreshAsync,
                                    SocialLoadingIndicator ring, StackPanel panel, FontIcon glyph, TextBlock text, Button button)
        {
            var refresh = new ListRefresh(container, failedBar, list, refreshAsync);
            _refreshes.Add(refresh);

            var behavior = Interaction.GetBehaviors(list).OfType<SocialFeedListBehavior>().FirstOrDefault();
            if (behavior != null)
            {
                behavior.BackToNewest = list.Header as UIElement;
                behavior.PagingFooter = list.Footer as SocialPagingFooter;
            }

            return new FeedView(refresh, ring, panel, glyph, text, button);
        }

        private void SocialPivot_PivotItemLoading(Pivot sender, PivotItemEventArgs args)
        {
            try
            {
                EnsureContent(args.Item);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not build a tab", ex);
            }
        }
    }
}
