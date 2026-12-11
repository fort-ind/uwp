using System;
using System.Linq;
using System.Threading;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public sealed partial class SocialPage
    {
        private void AddFollowRequestHandler(EventHookups handlers)
        {
            handlers.Add(() => SocialFollowRequestService.Changed += OnFollowRequestChanged,
                         () => SocialFollowRequestService.Changed -= OnFollowRequestChanged,
                         ApplyPendingRequests);
        }

        private async void RefreshPendingRequests()
        {
            try
            {
                await SocialFollowRequestService.RefreshPendingAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not check the pending follow requests", ex);
            }
        }

        private void OnFollowRequestChanged(object sender, SocialFollowRequestChangedEventArgs e)
        {
            Dispatcher.RunGuarded("SocialPage: could not show a follow request change", () =>
            {
                if (e.UserId == null)
                {
                    ApplyPendingRequests();
                    return;
                }

                foreach (var item in _notifications.Where(i => i.IsFollowRequest
                                                               && string.Equals(i.Actor.Id, e.UserId, StringComparison.Ordinal)))
                {
                    item.RequestState = e.State;
                }
            });
        }

        private void ApplyPendingRequests()
        {
            var undecided = _notifications.Where(i => i.IsFollowRequest
                                                       && (i.RequestState == SocialFollowRequestState.Pending
                                                           || i.RequestState == SocialFollowRequestState.None));
            foreach (var item in undecided.ToList())
            {
                item.RequestState = SocialFollowRequestService.StateOf(item.Actor.Id);
            }
        }

        private void FollowRequestAccept_Click(object sender, RoutedEventArgs e)
        {
            RespondToRequest(sender, true);
        }

        private void FollowRequestReject_Click(object sender, RoutedEventArgs e)
        {
            RespondToRequest(sender, false);
        }

        private async void RespondToRequest(object sender, bool accept)
        {
            var item = (sender as FrameworkElement)?.DataContext as SocialFeedItem;
            try
            {
                if (item == null || !item.IsFollowRequest || item.RequestBusy) return;

                item.RequestBusy = true;
                var state = await SocialFollowRequestService.RespondAsync(this, item.Actor, accept);
                if (state.HasValue)
                {
                    item.RequestState = state.Value;
                    AutomationHelper.AnnounceStatus(this, SocialFollowRequestService.OutcomeText(state.Value), "SocialFollowRequest");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPage: could not answer the follow request", ex);
            }
            finally
            {
                if (item != null) item.RequestBusy = false;
            }
        }
    }
}
