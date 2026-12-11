using System;
using System.Threading;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class ProfilePage
    {
        private void AddFollowRequestHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialFollowRequestService.Changed += OnFollowRequestChanged,
                         () => SocialFollowRequestService.Changed -= OnFollowRequestChanged);
        }

        private async void RefreshPendingRequests()
        {
            try
            {
                if (ProfileService.CurrentUser == null) return;

                await SocialFollowRequestService.RefreshPendingAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfilePage: could not check the pending follow requests", ex);
            }
        }

        private void OnFollowRequestChanged(object sender, SocialFollowRequestChangedEventArgs e)
        {
            Dispatcher.RunGuarded("ProfilePage: could not show the follow requests", () =>
            {
                if (!_released) UpdateFollowRequestsBanner();
            });
        }

        private void UpdateFollowRequestsBanner()
        {
            var count = ProfileService.CurrentUser == null ? 0 : SocialFollowRequestService.PendingCount.GetValueOrDefault();
            if (count <= 0)
            {
                FollowRequestsInfoBar.IsOpen = false;
                return;
            }

            FollowRequestsInfoBar.Message = SocialFollowRequestService.PendingCountIsPartial
                                            ? LocalizedStrings.Format("FollowRequestsBannerManyFormat", count)
                                            : count == 1
                                              ? LocalizedStrings.Get("FollowRequestsBannerOne")
                                              : LocalizedStrings.Format("FollowRequestsBannerFormat", count);
            FollowRequestsInfoBar.IsOpen = true;
        }

        private void FollowRequestsViewButton_Click(object sender, RoutedEventArgs e)
        {
            Details_FollowListRequested(this, SocialFollowList.Requests);
        }
    }
}
