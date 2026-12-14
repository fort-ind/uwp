using System;
using System.Collections.ObjectModel;
using System.Threading;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SettingsAccountPage
    {
        private const int SentRequestsFirstPage = 10;

        private const int SentRequestsMorePage = 30;

        private readonly ObservableCollection<SocialUserItem> _sentRequests = new ObservableCollection<SocialUserItem>();

        private string _sentRequestsAccount;

        private bool _sentRequestsRequested;

        private bool _sentRequestsHasMore;

        private bool _sentRequestsLastWasMore;

        private int _sentRequestsVersion;

        private ModerationState _sentRequestsState;

        private void AddSentRequestsHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialFollowService.Changed += SentRequests_FollowChanged,
                         () => SocialFollowService.Changed -= SentRequests_FollowChanged);
        }

        private void SentRequests_FollowChanged(object sender, SocialFollowChangedEventArgs e)
        {
            Dispatcher.RunGuarded("SettingsAccountPage: could not show a follow change", () =>
            {
                if (e.User == null)
                {
                    foreach (var item in _sentRequests) item.RefreshFollowState();
                    return;
                }

                foreach (var item in _sentRequests) item.Apply(e.User);
            });
        }

        private void LoadSentRequests()
        {
            var account = SocialContentService.CurrentAccountId();
            SentRequestsSection.Visibility = account == null ? Visibility.Collapsed : Visibility.Visible;

            if (!string.Equals(account, _sentRequestsAccount, StringComparison.Ordinal))
            {
                _sentRequestsAccount = account;
                _sentRequestsVersion++;
                _sentRequestsRequested = false;
                _sentRequestsHasMore = false;
                _sentRequests.Clear();
            }

            if (account == null) return;

            if (SentRequestsList.ItemsSource == null) SentRequestsList.ItemsSource = _sentRequests;

            if (!_sentRequestsRequested || _sentRequestsState == ModerationState.NeedsPermission)
            {
                LoadSentRequestsPage(false);
            }
            else
            {
                ApplySentRequestsState();
            }
        }

        private async void LoadSentRequestsPage(bool more)
        {
            var version = ++_sentRequestsVersion;
            _sentRequestsRequested = true;
            _sentRequestsLastWasMore = more;

            try
            {
                if (!SocialPermissions.Has(SocialPermissions.ReadFollowing))
                {
                    SetSentRequestsState(ModerationState.NeedsPermission);
                    return;
                }

                SetSentRequestsState(ModerationState.Loading);

                var token = await MisskeyAuthService.TryGetTokenAsync();
                var untilId = more && _sentRequests.Count > 0 ? _sentRequests[_sentRequests.Count - 1].PagingId : null;
                var limit = more ? SentRequestsMorePage : SentRequestsFirstPage;
                var result = await SocialApiService.GetSentFollowRequestsAsync(token, untilId, limit, CancellationToken.None);
                if (version != _sentRequestsVersion) return;

                if (result.Status == SocialApiStatus.PermissionDenied)
                {
                    SocialPermissions.Forget(SocialPermissions.ReadFollowing);
                    SetSentRequestsState(ModerationState.NeedsPermission);
                    return;
                }

                if (result.Status != SocialApiStatus.Ok)
                {
                    SetSentRequestsState(ModerationState.Failed);
                    return;
                }

                if (!more) _sentRequests.Clear();
                foreach (var item in SocialUserItem.CreateSent(result.Value))
                {
                    _sentRequests.Add(item);
                }

                _sentRequestsHasMore = result.Value.Count >= limit;
                SetSentRequestsState(_sentRequests.Count == 0 ? ModerationState.Empty : ModerationState.Ready);
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsAccountPage: could not load the sent follow requests", ex);
                if (version == _sentRequestsVersion) SetSentRequestsState(ModerationState.Failed);
            }
        }

        private void SetSentRequestsState(ModerationState state)
        {
            _sentRequestsState = state;
            ApplySentRequestsState();
        }

        private void ApplySentRequestsState()
        {
            var state = _sentRequestsState;
            SentRequestsLoadingRing.IsActive = state == ModerationState.Loading;
            SentRequestsLoadingRing.Visibility = state == ModerationState.Loading ? Visibility.Visible : Visibility.Collapsed;
            SentRequestsMoreButton.Visibility = state == ModerationState.Ready && _sentRequestsHasMore ? Visibility.Visible : Visibility.Collapsed;

            var showPanel = state == ModerationState.Empty || state == ModerationState.Failed || state == ModerationState.NeedsPermission;
            SentRequestsStatePanel.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;
            if (!showPanel) return;

            switch (state)
            {
                case ModerationState.Empty:
                    SentRequestsStateText.Text = LocalizedStrings.Get("SocialSentRequestsEmpty");
                    SentRequestsStateButton.Visibility = Visibility.Collapsed;
                    break;
                case ModerationState.Failed:
                    SentRequestsStateText.Text = LocalizedStrings.Get("SocialSentRequestsFailed");
                    SentRequestsStateButton.Content = LocalizedStrings.Get("SocialRetryButton");
                    SentRequestsStateButton.Visibility = Visibility.Visible;
                    break;
                default:
                    SentRequestsStateText.Text = LocalizedStrings.Get("SocialSentRequestsNeedsPermission");
                    SentRequestsStateButton.Content = LocalizedStrings.Get("SocialFollowRequestsSignInButton");
                    SentRequestsStateButton.Visibility = Visibility.Visible;
                    break;
            }

            AutomationHelper.AnnounceLiveRegion(SentRequestsStateText);
        }

        private async void SentRequestsStateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_sentRequestsState == ModerationState.NeedsPermission)
                {
                    await SocialPermissions.OfferSignInAsync(this, SocialSignInPrompt.FollowRequests);
                }
                else if (_sentRequestsState == ModerationState.Failed)
                {
                    LoadSentRequestsPage(_sentRequestsLastWasMore && _sentRequests.Count > 0);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsAccountPage: sent follow requests retry failed", ex);
            }
        }

        private void SentRequestsMoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (_sentRequestsState == ModerationState.Ready && _sentRequestsHasMore) LoadSentRequestsPage(true);
        }

        private async void SentRequestsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            try
            {
                var item = e.ClickedItem as SocialUserItem;
                if (item != null) await SocialWindows.ShowUserAsync(item.User);
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsAccountPage: could not open the profile", ex);
            }
        }
    }
}
