using System;
using System.Collections.ObjectModel;
using System.Threading;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    public sealed partial class SocialAnnouncementsPage : Page, IReleasablePage
    {
        private const int FirstPage = 10;

        private const int MorePage = 20;

        private const string EmptyGlyph = "";

        private const string FailedGlyph = "";

        private enum ListState
        {
            Loading,
            Ready,
            Empty,
            Failed
        }

        private sealed class Feed
        {
            public Feed(bool isActive)
            {
                IsActive = isActive;
            }

            public bool IsActive { get; private set; }

            public ObservableCollection<SocialAnnouncementItem> Items { get; } = new ObservableCollection<SocialAnnouncementItem>();

            public bool Requested { get; set; }

            public bool HasMore { get; set; }

            public bool LastWasMore { get; set; }

            public int Version { get; set; }

            public ListState State { get; set; }
        }

        private readonly Feed _current = new Feed(true);

        private readonly Feed _past = new Feed(false);

        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

        private readonly EventHookups _handlers = new EventHookups();

        private Feed _shown;

        private string _account;

        private bool _released;

        public SocialAnnouncementsPage()
        {
            this.InitializeComponent();

            _handlers.Add(() => ProfileService.AuthStateChanged += ProfileService_AuthStateChanged,
                          () => ProfileService.AuthStateChanged -= ProfileService_AuthStateChanged);
        }

        private bool IsReleased
        {
            get { return _released; }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            try
            {
                if (_released) return;

                _account = SocialContentService.CurrentAccountId();
                if (CurrentTab.IsChecked.GetValueOrDefault()) Show(_current);
                else if (PastTab.IsChecked.GetValueOrDefault()) Show(_past);
                else CurrentTab.IsChecked = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialAnnouncementsPage: could not show the announcements", ex);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);

            if (e.NavigationMode == NavigationMode.Back) Release();
        }

        public void Release()
        {
            if (_released) return;
            _released = true;

            _handlers.Detach();

            try
            {
                _cancellation.Cancel();
                _cancellation.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialAnnouncementsPage: could not cancel the pending load", ex);
            }

            _current.Items.Clear();
            _past.Items.Clear();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_released) return;

            _handlers.Attach();
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
        }

        private void ProfileService_AuthStateChanged(object sender, bool isSignedIn)
        {
            Dispatcher.RunGuarded("SocialAnnouncementsPage: could not reload after an account change", () =>
            {
                var account = SocialContentService.CurrentAccountId();
                if (_released || string.Equals(account, _account, StringComparison.Ordinal)) return;

                _account = account;
                foreach (var feed in new[] { _current, _past })
                {
                    feed.Version++;
                    feed.Requested = false;
                    feed.HasMore = false;
                    feed.Items.Clear();
                }

                if (_shown != null) Show(_shown);
            });
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                Show(sender == PastTab ? _past : _current);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialAnnouncementsPage: could not switch tabs", ex);
            }
        }

        private void Show(Feed feed)
        {
            if (_released) return;

            _shown = feed;
            AnnouncementsList.ItemsSource = feed.Items;
            AutomationProperties.SetName(AnnouncementsList, LocalizedStrings.Get(feed.IsActive
                                                                                ? "SocialAnnouncementsCurrentListName"
                                                                                : "SocialAnnouncementsPastListName"));

            if (!feed.Requested)
            {
                Load(feed, false);
            }
            else
            {
                ApplyState(feed);
            }
        }

        private async void Load(Feed feed, bool more)
        {
            var version = ++feed.Version;
            feed.Requested = true;
            feed.LastWasMore = more;

            try
            {
                SetState(feed, ListState.Loading);

                var token = await MisskeyAuthService.TryGetTokenAsync();
                var untilId = more && feed.Items.Count > 0 ? feed.Items[feed.Items.Count - 1].PagingId : null;
                var limit = more ? MorePage : FirstPage;
                var result = await SocialApiService.GetAnnouncementsAsync(token, feed.IsActive, untilId, limit, _cancellation.Token);
                if (IsReleased || version != feed.Version) return;

                if (result.Status != SocialApiStatus.Ok)
                {
                    SetState(feed, ListState.Failed);
                    return;
                }

                if (!more) feed.Items.Clear();
                foreach (var announcement in result.Value)
                {
                    feed.Items.Add(new SocialAnnouncementItem(announcement));
                }

                feed.HasMore = result.Value.Count >= limit;
                SetState(feed, feed.Items.Count == 0 ? ListState.Empty : ListState.Ready);
            }
            catch (OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine("SocialAnnouncementsPage: load cancelled");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialAnnouncementsPage: could not load the announcements", ex);
                if (!IsReleased && version == feed.Version) SetState(feed, ListState.Failed);
            }
        }

        private void SetState(Feed feed, ListState state)
        {
            feed.State = state;
            if (feed == _shown) ApplyState(feed);
        }

        private void ApplyState(Feed feed)
        {
            var state = feed.State;
            var first = feed.Items.Count == 0;
            var loadingMore = state == ListState.Loading && !first;
            var loadingFirst = state == ListState.Loading && first;
            LoadingRing.IsActive = loadingMore;
            LoadingRing.Visibility = loadingMore ? Visibility.Visible : Visibility.Collapsed;
            FirstLoadingRing.IsActive = loadingFirst;
            FirstLoadingRing.Visibility = loadingFirst ? Visibility.Visible : Visibility.Collapsed;
            var moreFailed = state == ListState.Failed && !first;
            MoreButton.Visibility = (state == ListState.Ready && feed.HasMore) || moreFailed ? Visibility.Visible : Visibility.Collapsed;
            if (moreFailed) AutomationHelper.AnnounceStatus(this, LocalizedStrings.Get("SocialAnnouncementsFailed"), "SocialAnnouncements");

            var showPanel = first && (state == ListState.Empty || state == ListState.Failed);
            StatePanel.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;
            if (!showPanel) return;

            if (state == ListState.Empty)
            {
                StateGlyph.Glyph = EmptyGlyph;
                StateText.Text = LocalizedStrings.Get(feed.IsActive ? "SocialAnnouncementsCurrentEmpty" : "SocialAnnouncementsPastEmpty");
                StateButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                StateGlyph.Glyph = FailedGlyph;
                StateText.Text = LocalizedStrings.Get("SocialAnnouncementsFailed");
                StateButton.Content = LocalizedStrings.Get("SocialRetryButton");
                StateButton.Visibility = Visibility.Visible;
            }

            AutomationHelper.AnnounceLiveRegion(StateText);
        }

        private void StateButton_Click(object sender, RoutedEventArgs e)
        {
            var feed = _shown;
            if (feed != null && feed.State == ListState.Failed) Load(feed, feed.LastWasMore && feed.Items.Count > 0);
        }

        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            var feed = _shown;
            if (feed == null || feed.Items.Count == 0) return;
            if ((feed.State == ListState.Ready && feed.HasMore) || feed.State == ListState.Failed) Load(feed, true);
        }
    }
}
