using System;
using System.Collections.ObjectModel;
using System.Threading;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialWebhookManager : UserControl
    {
        private readonly ObservableCollection<SocialWebhookItem> _items = new ObservableCollection<SocialWebhookItem>();

        private readonly EventHookups _handlers = new EventHookups();

        private ManagerState _state;

        private string _account;

        private bool _requested;

        private bool _active;

        private int _version;

        public SocialWebhookManager()
        {
            this.InitializeComponent();

            WebhookList.ItemsSource = _items;

            _handlers.Add(() => ProfileService.AuthStateChanged += OnAuthStateChanged,
                          () => ProfileService.AuthStateChanged -= OnAuthStateChanged)
                     .Add(() => SocialPermissions.Changed += OnPermissionsChanged,
                          () => SocialPermissions.Changed -= OnPermissionsChanged);

            Loaded += SocialWebhookManager_Loaded;
            Unloaded += SocialWebhookManager_Unloaded;
        }

        private enum ManagerState
        {
            SignedOut,
            NeedsPermission,
            Loading,
            Failed,
            Empty,
            Ready
        }

        public void Show()
        {
            _active = true;
            Visibility = Visibility.Visible;
            Refresh();
        }

        public void Hide()
        {
            StopLoading();
            Visibility = Visibility.Collapsed;
        }

        public void Release()
        {
            StopLoading();
            _handlers.Detach();
        }

        private void StopLoading()
        {
            _active = false;
            _version++;
            if (_state == ManagerState.Loading) _requested = false;
        }

        private void SocialWebhookManager_Loaded(object sender, RoutedEventArgs e)
        {
            _handlers.Attach();
            if (_active) Refresh();
        }

        private void SocialWebhookManager_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
        }

        private void OnAuthStateChanged(object sender, bool isSignedIn)
        {
            Dispatcher.RunGuarded("SocialWebhookManager: could not follow the sign-in change", () =>
            {
                if (_active) Refresh();
            });
        }

        private void OnPermissionsChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("SocialWebhookManager: could not follow a permission change", () =>
            {
                if (_active && _state == ManagerState.NeedsPermission) Load();
            });
        }

        private void Refresh()
        {
            var account = SocialContentService.CurrentAccountId();
            if (!string.Equals(account, _account, StringComparison.Ordinal))
            {
                _account = account;
                _version++;
                _requested = false;
                _items.Clear();
            }

            if (account == null)
            {
                SetState(ManagerState.SignedOut);
                return;
            }

            if (!_requested || _state == ManagerState.NeedsPermission || _state == ManagerState.Failed)
            {
                Load();
            }
            else
            {
                ApplyState();
            }
        }

        private async void Load()
        {
            var version = ++_version;
            _requested = true;
            try
            {
                if (_items.Count == 0) SetState(ManagerState.Loading);

                var result = await SocialWebhookService.FetchAsync(CancellationToken.None);
                if (version != _version) return;

                if (result.Status == SocialApiStatus.PermissionDenied)
                {
                    SetState(ManagerState.NeedsPermission);
                    return;
                }

                if (result.Status != SocialApiStatus.Ok)
                {
                    SetState(ManagerState.Failed);
                    return;
                }

                _items.Clear();
                foreach (var webhook in result.Value)
                {
                    _items.Add(new SocialWebhookItem(webhook));
                }

                SetState(_items.Count == 0 ? ManagerState.Empty : ManagerState.Ready);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: could not load the webhooks", ex);
                if (version == _version) SetState(ManagerState.Failed);
            }
        }

        private void SetState(ManagerState state)
        {
            _state = state;
            ApplyState();
        }

        private void ApplyState()
        {
            var state = _state;
            LoadingRing.IsActive = state == ManagerState.Loading;
            LoadingRing.Visibility = state == ManagerState.Loading ? Visibility.Visible : Visibility.Collapsed;
            WebhookList.Visibility = state == ManagerState.Ready ? Visibility.Visible : Visibility.Collapsed;

            var listed = state == ManagerState.Ready || state == ManagerState.Empty;
            var limit = SocialPolicies.Current.WebhookLimit;
            var full = listed && limit.HasValue && _items.Count >= limit.GetValueOrDefault();
            AddButton.Visibility = listed ? Visibility.Visible : Visibility.Collapsed;
            AddButton.IsEnabled = !full;
            LimitText.Text = full ? LocalizedStrings.Format("SocialWebhookLimitReachedFormat", limit.GetValueOrDefault()) : "";
            LimitText.Visibility = full ? Visibility.Visible : Visibility.Collapsed;

            string text = null;
            string button = null;
            switch (state)
            {
                case ManagerState.SignedOut:
                    text = LocalizedStrings.Get("SocialWebhookSignedOut");
                    button = LocalizedStrings.Get("SocialWebhookSignInButton");
                    break;
                case ManagerState.NeedsPermission:
                    text = LocalizedStrings.Get("SocialWebhookNeedsPermission");
                    button = LocalizedStrings.Get("SocialSignInAgainButton");
                    break;
                case ManagerState.Failed:
                    text = LocalizedStrings.Get("SocialWebhookLoadFailed");
                    button = LocalizedStrings.Get("SocialRetryButton");
                    break;
                case ManagerState.Empty:
                    text = LocalizedStrings.Get("SocialWebhookEmpty");
                    break;
            }

            StatePanel.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
            StateText.Text = text ?? "";
            StateButton.Content = button ?? "";
            StateButton.Visibility = button == null ? Visibility.Collapsed : Visibility.Visible;
            if (text != null) AutomationHelper.AnnounceLiveRegion(StateText);
        }

        private async void StateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                switch (_state)
                {
                    case ManagerState.SignedOut:
                        await WindowManagerService.ShowSignInInMainWindowAsync();
                        break;
                    case ManagerState.NeedsPermission:
                        await SocialPermissions.OfferSignInAsync(this, SocialSignInPrompt.Webhooks);
                        break;
                    case ManagerState.Failed:
                        Load();
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: the state button failed", ex);
            }
        }

        private async void AddButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (await SocialWebhookService.EditAsync(this, null))
                {
                    Load();
                    AutomationHelper.AnnounceStatus(this, LocalizedStrings.Get("SocialWebhookAddedAnnouncement"), "SocialWebhook");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: could not add a webhook", ex);
            }
        }

        private async void EditButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = ItemOf(sender);
                if (item == null) return;

                if (await SocialWebhookService.EditAsync(this, item.Webhook))
                {
                    Load();
                    AutomationHelper.AnnounceStatus(this, LocalizedStrings.Format("SocialWebhookSavedAnnouncementFormat", item.Name), "SocialWebhook");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: could not edit a webhook", ex);
            }
        }

        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = ItemOf(sender);
                if (item == null) return;

                if (await SocialWebhookService.DeleteAsync(this, item.Webhook))
                {
                    _items.Remove(item);
                    SetState(_items.Count == 0 ? ManagerState.Empty : ManagerState.Ready);
                    AutomationHelper.AnnounceStatus(this, LocalizedStrings.Format("SocialWebhookDeletedAnnouncementFormat", item.Name), "SocialWebhook");
                    AddButton.Focus(FocusState.Programmatic);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: could not delete a webhook", ex);
            }
        }

        private async void ActiveToggle_Toggled(object sender, RoutedEventArgs e)
        {
            try
            {
                var toggle = sender as ToggleSwitch;
                var item = ItemOf(sender);
                if (toggle == null || item == null || toggle.IsOn == item.IsActive) return;

                var active = toggle.IsOn;
                var before = item.Webhook;
                item.Webhook = before.WithActive(active);
                if (!await SocialWebhookService.SetActiveAsync(this, before, active))
                {
                    if (_items.Contains(item)) item.Webhook = before;
                    toggle.IsOn = before.IsActive;
                    return;
                }

                AutomationHelper.AnnounceStatus(this, LocalizedStrings.Format(active ? "SocialWebhookResumedAnnouncementFormat" : "SocialWebhookPausedAnnouncementFormat", item.Name),
                                                "SocialWebhook");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialWebhookManager: could not pause or resume a webhook", ex);
            }
        }

        private SocialWebhookItem ItemOf(object sender)
        {
            var element = sender as FrameworkElement;
            var item = element == null ? null : element.DataContext as SocialWebhookItem;
            return item != null && _items.Contains(item) ? item : null;
        }
    }
}
