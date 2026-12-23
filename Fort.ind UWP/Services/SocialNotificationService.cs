using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Background;
using Windows.Storage;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    public static class SocialNotificationService
    {
        private const int MaximumToastTagLength = 64;

        private static readonly TimeSpan BackgroundBudget = TimeSpan.FromSeconds(25);

        private static readonly TimeSpan CountRefreshDelay = TimeSpan.FromSeconds(1);

        private static readonly object s_lock = new object();

        private static readonly SemaphoreSlim s_reconcileGate = new SemaphoreSlim(1, 1);

        private static readonly SemaphoreSlim s_checkGate = new SemaphoreSlim(1, 1);

        private static readonly Debouncer s_countDebounce = new Debouncer();

        private static bool s_initialized;

        private static volatile bool s_active;

        private static volatile int s_unreadCount = -1;

        private static readonly SocialStreamKeeper s_stream =
            new SocialStreamKeeper(s_lock, "SocialNotificationService", SocialStream.MainChannel, () => s_active, TimeSpan.Zero)
            {
                Attach = stream => stream.MessageReceived += OnStreamMessage,
                Detach = stream => stream.MessageReceived -= OnStreamMessage,
                Connected = (stream, reconnected) => () => CatchUpAfterConnect(reconnected)
            };

        private static volatile bool s_needsSignInAgain;

        public static event EventHandler<SocialNotification> NotificationArrived;

        public static event EventHandler NeedsSignInAgainChanged;

        public static event EventHandler UnreadChanged;

        public static int UnreadCount
        {
            get { return Math.Max(0, s_unreadCount); }
        }

        public static event EventHandler Flushed;

        public static event EventHandler Reconnected;

        public static event EventHandler GroupingChanged;

        public static bool GroupsNotifications
        {
            get { return AppSettings.ReadBool(AppConstants.SettingSocialGroupNotifications, true); }
            set
            {
                if (value == GroupsNotifications) return;

                AppSettings.Write(AppConstants.SettingSocialGroupNotifications, value);
                Raise(GroupingChanged, "grouping");
            }
        }

        public static bool NeedsSignInAgain
        {
            get { return s_needsSignInAgain; }
        }

        public static bool BackgroundAccessDenied { get; private set; }

        public static bool Enabled
        {
            get { return AppSettings.ReadBool(AppConstants.SettingSocialNotificationsEnabled, true); }
            set { AppSettings.Write(AppConstants.SettingSocialNotificationsEnabled, value); }
        }

        public static bool BackgroundCheckEnabled
        {
            get { return AppSettings.ReadBool(AppConstants.SettingSocialBackgroundCheck, true); }
            set { AppSettings.Write(AppConstants.SettingSocialBackgroundCheck, value); }
        }

        public static bool OwnsBadge
        {
            get { return Enabled && ReadActiveAccount() != null; }
        }

        public static bool SignInAgainDismissed
        {
            get
            {
                var user = ProfileService.CurrentUser;
                return user != null &&
                       string.Equals(AppSettings.ReadString(AppConstants.SettingSocialSignInAgainDismissed, null), AccountOf(user),
                                     StringComparison.Ordinal);
            }
        }

        public static void DismissSignInAgain()
        {
            var user = ProfileService.CurrentUser;
            if (user == null) return;

            AppSettings.Write(AppConstants.SettingSocialSignInAgainDismissed, AccountOf(user));
        }

        public static void Initialize()
        {
            lock (s_lock)
            {
                if (s_initialized) return;
                s_initialized = true;
            }

            ProfileService.AuthStateChanged += OnAuthStateChanged;
        }

        private static void OnAuthStateChanged(object sender, bool isSignedIn)
        {
            ReconcileInBackground();
        }

        public static async void ReconcileInBackground()
        {
            try
            {
                await ReconcileAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: reconcile failed", ex);
            }
        }

        public static async Task ReconcileAsync()
        {
            await s_reconcileGate.WaitAsync();
            try
            {
                var user = ProfileService.CurrentUser;
                var wanted = Enabled && user != null;
                var wasActive = s_active;
                var previousAccount = ReadActiveAccount();
                s_active = wanted;

                if (wanted)
                {
                    var account = AccountOf(user);
                    AppSettings.Write(AppConstants.SettingSocialNotificationsAccount, account);

                    if (previousAccount != null && !string.Equals(previousAccount, account, StringComparison.Ordinal))
                    {
                        LeaveAccount(true);
                    }

                    await ApplyBackgroundCheckAsync();
                    await SocialToastActions.EnsureRegisteredAsync();

                    s_stream.Start();

                    await ProbeNotificationsPermissionAsync();
                    await RefreshUnreadCountAsync(CancellationToken.None);
                    return;
                }

                AppSettings.Write(AppConstants.SettingSocialNotificationsAccount, null);
                UnregisterBackgroundCheck();
                SocialToastActions.Unregister();
                LeaveAccount(wasActive || previousAccount != null || ReadWatermark().HasValue);
            }
            finally
            {
                s_reconcileGate.Release();
            }
        }

        public static async Task UpdateBackgroundCheckAsync()
        {
            await s_reconcileGate.WaitAsync();
            try
            {
                if (s_active)
                {
                    await ApplyBackgroundCheckAsync();
                }
            }
            finally
            {
                s_reconcileGate.Release();
            }
        }

        public static async void UpdateBackgroundCheckInBackground()
        {
            try
            {
                await UpdateBackgroundCheckAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: background check update failed", ex);
            }
        }

        private static async Task ApplyBackgroundCheckAsync()
        {
            if (BackgroundCheckEnabled)
            {
                await EnsureBackgroundCheckAsync();
            }
            else
            {
                UnregisterBackgroundCheck();
            }
        }

        private static void LeaveAccount(bool clearState)
        {
            s_stream.Stop();
            SetNeedsSignInAgain(false);
            SocialTileService.Withdraw();

            if (clearState)
            {
                ClearState();
            }
        }

        public static void OnSuspending()
        {
            s_stream.Suspend();
        }

        public static void OnResuming()
        {
            s_stream.Resume();
        }

        public static void ReapplyBadge()
        {
            var count = s_unreadCount;
            if (OwnsBadge && count >= 0)
            {
                LiveTileService.UpdateBadge(count);
            }
        }

        public static async void RefreshTileInBackground()
        {
            try
            {
                var account = ReadActiveAccount();
                if (!s_active || account == null) return;

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                await RefreshTileAsync(token, account, s_unreadCount, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: tile refresh failed", ex);
            }
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNotification>>> FetchNotificationsAsync(
            string untilId, bool markAsRead, CancellationToken cancellationToken)
        {
            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.GetNotificationsAsync(token, untilId, AppConstants.SocialFeedPageSize,
                                                                      markAsRead, cancellationToken);
            ObservePermission(result.Status);
            if (result.Status == SocialApiStatus.Ok && markAsRead)
            {
                ApplyUnreadCount(0);
            }

            return result;
        }

        public static async Task<int> GetUnreadCountAsync(CancellationToken cancellationToken)
        {
            var known = s_unreadCount;
            if (s_active && known >= 0) return known;

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var me = await SocialApiService.GetMeAsync(token, cancellationToken);
            if (me.Status != SocialApiStatus.Ok) return -1;

            await ProfileService.OfferRefreshedProfileAsync(token, me.Value.Profile);
            return me.Value.UnreadCount;
        }

        public static void OfferUnreadCount(string accountId, int? count)
        {
            if (!count.HasValue || !s_active || !IsActiveAccount(accountId)) return;

            var previous = s_unreadCount;
            ApplyUnreadCount(count.Value);

            if (count.Value > 0 && count.Value != previous)
            {
                RefreshTileInBackground();
            }
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> FetchMentionsAsync(
            string untilId, CancellationToken cancellationToken)
        {
            var token = await MisskeyAuthService.TryGetTokenAsync();
            return await SocialApiService.GetMentionsAsync(token, untilId, AppConstants.SocialFeedPageSize, cancellationToken);
        }

        public static async Task MarkAllReadAsync()
        {
            try
            {
                var token = await MisskeyAuthService.TryGetTokenAsync();
                var result = await SocialApiService.GetNotificationsAsync(token, null, 1, true, CancellationToken.None);
                ObservePermission(result.Status);
                if (result.Status == SocialApiStatus.Ok)
                {
                    ApplyUnreadCount(0);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: mark read failed", ex);
            }
        }

        public static async Task<string> MarkAllReadInBackgroundAsync(string account, CancellationToken cancellationToken)
        {
            if (!IsActiveAccount(account)) return LocalizedStrings.Get("SocialToastFailedAccount");

            var token = await MisskeyAuthService.TryGetTokenAsync();
            if (string.IsNullOrEmpty(token)) return LocalizedStrings.Get("SocialToastFailedSignedOut");

            var result = await SocialApiService.GetNotificationsAsync(token, null, 1, true, cancellationToken);
            ObservePermission(result.Status);
            if (result.Status == SocialApiStatus.PermissionDenied) return LocalizedStrings.Get("SocialToastFailedPermission");
            if (result.Status != SocialApiStatus.Ok) return LocalizedStrings.Get("SocialActionErrorGeneric");

            ApplyUnreadCount(0);
            return null;
        }

        public static async Task<bool?> FlushAsync(UIElement owner)
        {
            if (!await SocialPermissions.EnsureAsync(owner, SocialPermissions.WriteNotifications, SocialSignInPrompt.Notifications))
            {
                return null;
            }

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.FlushNotificationsAsync(token, CancellationToken.None);
            if (result.Status == SocialApiStatus.PermissionDenied)
            {
                await SocialPermissions.HandleDeniedAsync(owner, SocialPermissions.WriteNotifications, SocialSignInPrompt.Notifications);
                return null;
            }

            if (result.Status != SocialApiStatus.Ok)
            {
                AppLog.Warning($"SocialNotificationService: clearing notifications failed ({result.Status})");
                return false;
            }

            ApplyUnreadCount(0);
            Raise(Flushed, "flush");
            return true;
        }

        private static void Raise(EventHandler handler, string what)
        {
            try
            {
                handler?.Invoke(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLog.Error($"SocialNotificationService: a {what} handler failed", ex);
            }
        }

        private static async Task ProbeNotificationsPermissionAsync()
        {
            try
            {
                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                var probe = await SocialApiService.GetNotificationsAsync(token, null, 1, false, CancellationToken.None);
                ObservePermission(probe.Status);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: permission probe failed", ex);
            }
        }

        private static void ObservePermission(SocialApiStatus notificationsStatus)
        {
            if (notificationsStatus == SocialApiStatus.Ok)
            {
                SetNeedsSignInAgain(false);
                AppSettings.Write(AppConstants.SettingSocialSignInAgainDismissed, null);
            }
            else if (notificationsStatus == SocialApiStatus.PermissionDenied)
            {
                SetNeedsSignInAgain(true);
            }
        }

        private static void SetNeedsSignInAgain(bool value)
        {
            lock (s_lock)
            {
                if (s_needsSignInAgain == value) return;
                s_needsSignInAgain = value;
            }

            NeedsSignInAgainChanged?.Invoke(null, EventArgs.Empty);
        }

        #region Background check

        public static bool IsBackgroundCheck(IBackgroundTaskInstance instance)
        {
            return instance != null && instance.Task != null &&
                   string.Equals(instance.Task.Name, AppConstants.SocialCheckTaskName, StringComparison.Ordinal);
        }

        public static async Task RunBackgroundCheckAsync(IBackgroundTaskInstance instance)
        {
            var deferral = instance.GetDeferral();
            using (var cts = new CancellationTokenSource(BackgroundBudget))
            {
                BackgroundTaskCanceledEventHandler onCanceled = (sender, reason) =>
                {
                    Debug.WriteLine($"SocialNotificationService: background check cancelled - {reason}");
                    try
                    {
                        cts.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                        Debug.WriteLine("SocialNotificationService: the check had already finished when it was cancelled");
                    }
                };
                instance.Canceled += onCanceled;

                try
                {
                    if (Enabled && BackgroundCheckEnabled && ReadActiveAccount() != null)
                    {
                        await RunCheckAsync(cts.Token);
                    }
                    else
                    {
                        UnregisterBackgroundCheck();
                        if (!Enabled || ReadActiveAccount() == null) SocialToastActions.Unregister();
                    }
                }
                catch (OperationCanceledException)
                {
                    AppLog.Warning("SocialNotificationService: background check ran out of time");
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialNotificationService: background check failed", ex);
                }
                finally
                {
                    instance.Canceled -= onCanceled;
                    deferral.Complete();
                }
            }
        }

        private static async Task EnsureBackgroundCheckAsync()
        {
            try
            {
                if (!await RequestBackgroundAccessAsync()) return;

                var minutes = BackgroundCheckMinutes;
                if (FindBackgroundCheck() != null)
                {
                    if (ReadRegisteredMinutes() == minutes) return;
                    UnregisterBackgroundCheck();
                }

                BackgroundTaskBuilder builder = new BackgroundTaskBuilder();
                builder.Name = AppConstants.SocialCheckTaskName;
                builder.IsNetworkRequested = true;
                builder.SetTrigger(new TimeTrigger(minutes, false));
                builder.AddCondition(new SystemCondition(SystemConditionType.InternetAvailable));
                builder.Register();

                AppSettings.Write(AppConstants.SettingSocialCheckRegisteredMinutes, minutes);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: could not register the background check", ex);
            }
        }

        internal static async Task<bool> RequestBackgroundAccessAsync()
        {
            RemoveAccessAfterUpdate();

            var status = await BackgroundExecutionManager.RequestAccessAsync();
            BackgroundAccessDenied = status == BackgroundAccessStatus.DeniedByUser ||
                                     status == BackgroundAccessStatus.DeniedBySystemPolicy;
            if (BackgroundAccessDenied)
            {
                Debug.WriteLine($"SocialNotificationService: background access is {status}");
            }

            return !BackgroundAccessDenied;
        }

        private static void RemoveAccessAfterUpdate()
        {
            var version = Package.Current.Id.Version;
            var stamp = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";

            if (string.Equals(AppSettings.ReadString(AppConstants.SettingBackgroundAccessVersion, null), stamp, StringComparison.Ordinal))
            {
                return;
            }

            BackgroundExecutionManager.RemoveAccess();
            AppSettings.Write(AppConstants.SettingBackgroundAccessVersion, stamp);
        }

        private static uint BackgroundCheckMinutes
        {
            get
            {
                var minutes = ProfileService.AutoRefreshEnabled ? ProfileService.AutoRefreshMinutes : 0;
                return (uint)Math.Max(AppConstants.SocialCheckMinimumMinutes, minutes);
            }
        }

        private static uint ReadRegisteredMinutes()
        {
            try
            {
                var stored = ApplicationData.Current.LocalSettings.Values[AppConstants.SettingSocialCheckRegisteredMinutes];
                return stored == null
                       ? (uint)AppConstants.SocialCheckMinimumMinutes
                       : Convert.ToUInt32(stored, CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: could not read the check interval", ex);
                return 0;
            }
        }

        private static IBackgroundTaskRegistration FindBackgroundCheck()
        {
            foreach (var registration in BackgroundTaskRegistration.AllTasks.Values)
            {
                if (string.Equals(registration.Name, AppConstants.SocialCheckTaskName, StringComparison.Ordinal))
                {
                    return registration;
                }
            }

            return null;
        }

        private static void UnregisterBackgroundCheck()
        {
            try
            {
                foreach (var registration in BackgroundTaskRegistration.AllTasks.Values.ToList())
                {
                    if (string.Equals(registration.Name, AppConstants.SocialCheckTaskName, StringComparison.Ordinal))
                    {
                        registration.Unregister(false);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: could not unregister the background check", ex);
            }
        }

        private static async Task RunCheckAsync(CancellationToken cancellationToken)
        {
            if (!await s_checkGate.WaitAsync(0)) return;

            try
            {
                var account = ReadActiveAccount();
                if (account == null) return;

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                var me = await SocialApiService.GetMeAsync(token, cancellationToken);
                if (me.Status != SocialApiStatus.Ok || !IsActiveAccount(account)) return;

                var count = me.Value.UnreadCount;
                ApplyUnreadCount(count);
                await ProfileService.OfferRefreshedProfileAsync(token, me.Value.Profile);
                SocialChatService.OfferHasUnread(account, me.Value.HasUnreadChat);
                await CheckChatAsync(token, account, me.Value.HasUnreadChat, cancellationToken);
                if (!IsActiveAccount(account)) return;

                if (!ReadWatermark().HasValue)
                {
                    await EstablishBaselineAsync(token, account, cancellationToken);
                    await RefreshTileAsync(token, account, count, cancellationToken);
                    return;
                }

                if (count == 0) return;

                var unread = await SocialApiService.GetNotificationsAsync(token, null,
                                                                          Math.Min(count, AppConstants.SocialFeedPageSize),
                                                                          false, cancellationToken);
                if (!IsActiveAccount(account)) return;

                ObservePermission(unread.Status);
                if (unread.Status != SocialApiStatus.Ok) return;

                await ToastUnclaimedAsync(unread.Value, account, cancellationToken);
                if (!IsActiveAccount(account)) return;

                await SocialTileService.ShowAsync(unread.Value, count, cancellationToken);
            }
            finally
            {
                s_checkGate.Release();
            }
        }

        private static async Task CheckChatAsync(string token, string account, bool hasUnreadChat, CancellationToken cancellationToken)
        {
            try
            {
                await SocialChatToasts.CheckAsync(token, account, hasUnreadChat, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: the chat check failed", ex);
            }
        }

        private static async Task ToastUnclaimedAsync(IReadOnlyList<SocialNotification> unread, string account,
                                                      CancellationToken cancellationToken)
        {
            var fresh = UnclaimedForToast(unread);
            if (fresh.Count == 0) return;

            if (fresh.Count <= AppConstants.SocialToastIndividualLimit)
            {
                foreach (var notification in fresh)
                {
                    if (!IsActiveAccount(account)) return;

                    if (TryClaimForToast(notification))
                    {
                        await ShowToastAsync(notification, cancellationToken);
                    }
                }
            }
            else if (ClaimForToast(fresh) > 0)
            {
                ShowSummaryToast(fresh.Count);
            }
        }

        private static async Task RefreshTileAsync(string token, string account, int count, CancellationToken cancellationToken)
        {
            if (count <= 0 || !SocialTileService.WantsPreviews) return;

            var newest = await SocialApiService.GetNotificationsAsync(token, null,
                                                                      Math.Min(count, AppConstants.SocialTilePreviewLimit),
                                                                      false, cancellationToken);
            if (!IsActiveAccount(account)) return;

            ObservePermission(newest.Status);
            if (newest.Status != SocialApiStatus.Ok) return;

            await SocialTileService.ShowAsync(newest.Value, count, cancellationToken);
        }

        private static async Task EstablishBaselineAsync(string token, string account, CancellationToken cancellationToken)
        {
            var newest = await SocialApiService.GetNotificationsAsync(token, null, 1, false, cancellationToken);
            if (!IsActiveAccount(account)) return;

            ObservePermission(newest.Status);
            if (newest.Status != SocialApiStatus.Ok) return;

            lock (s_lock)
            {
                if (ReadWatermark().HasValue || !IsActiveAccount(account)) return;
                WriteWatermark(newest.Value.Count > 0 ? newest.Value[0].CreatedAt : DateTimeOffset.MinValue);
            }
        }

        #endregion

        #region Toasts, badge and read state

        private static async Task RefreshUnreadCountAsync(CancellationToken cancellationToken)
        {
            try
            {
                var account = ReadActiveAccount();
                if (account == null) return;

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                var me = await SocialApiService.GetMeAsync(token, cancellationToken);
                if (me.Status == SocialApiStatus.Ok && s_active && IsActiveAccount(account))
                {
                    ApplyUnreadCount(me.Value.UnreadCount);
                    SocialChatService.OfferHasUnread(account, me.Value.HasUnreadChat);
                    await ProfileService.OfferRefreshedProfileAsync(token, me.Value.Profile);
                    await RefreshTileAsync(token, account, me.Value.UnreadCount, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: unread count refresh failed", ex);
            }
        }

        private static async void ScheduleCountRefresh()
        {
            try
            {
                CancellationToken token;
                lock (s_lock)
                {
                    token = s_countDebounce.Restart();
                }

                await Task.Delay(CountRefreshDelay, token);
                await RefreshUnreadCountAsync(CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("SocialNotificationService: count refresh superseded by a newer one");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: scheduled count refresh failed", ex);
            }
        }

        private static void SetUnreadCount(int count)
        {
            var previous = UnreadCount;
            s_unreadCount = count;
            if (previous == UnreadCount) return;

            try
            {
                UnreadChanged?.Invoke(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: an unread count handler failed", ex);
            }
        }

        private static void ApplyUnreadCount(int count)
        {
            SetUnreadCount(count);

            if (OwnsBadge)
            {
                LiveTileService.UpdateBadge(count);
            }

            if (count == 0)
            {
                LiveTileService.RemoveToastGroup(AppConstants.SocialToastGroup);
                SocialTileService.Withdraw();
            }
        }

        private static void ClearState()
        {
            SetUnreadCount(-1);

            lock (s_lock)
            {
                s_countDebounce.Cancel();
                ApplicationData.Current.LocalSettings.Values.Remove(AppConstants.SettingSocialToastedThrough);
                ApplicationData.Current.LocalSettings.Values.Remove(AppConstants.SettingSocialToastedIds);
            }

            LiveTileService.ClearBadge();
            LiveTileService.RemoveToastGroup(AppConstants.SocialToastGroup);
            SocialChatToasts.ClearState();
        }

        private static bool TryClaimForToast(SocialNotification notification)
        {
            return ClaimForToast(new[] { notification }) > 0;
        }

        private static int ClaimForToast(IReadOnlyList<SocialNotification> notifications)
        {
            lock (s_lock)
            {
                var floor = ReadWatermark();
                var toasted = ReadToasted();

                var claimed = notifications.Where(n => IsUnclaimed(n, floor, toasted)).ToList();
                if (claimed.Count == 0) return 0;

                foreach (var notification in claimed)
                {
                    toasted[ToastKeyFor(notification)] = notification.CreatedAt.UtcTicks;
                }

                var newFloor = floor ?? claimed.Min(n => n.CreatedAt);
                while (toasted.Count > AppConstants.SocialToastedIdLimit)
                {
                    var oldest = toasted.OrderBy(entry => entry.Value).First();
                    toasted.Remove(oldest.Key);

                    var oldestAt = new DateTimeOffset(oldest.Value, TimeSpan.Zero);
                    if (oldestAt > newFloor) newFloor = oldestAt;
                }

                if (newFloor != floor)
                {
                    WriteWatermark(newFloor);
                }
                WriteToasted(toasted);

                return claimed.Count;
            }
        }

        private static List<SocialNotification> UnclaimedForToast(IEnumerable<SocialNotification> notifications)
        {
            lock (s_lock)
            {
                var floor = ReadWatermark();
                var toasted = ReadToasted();

                return notifications.Where(n => IsUnclaimed(n, floor, toasted))
                                    .OrderBy(n => n.CreatedAt)
                                    .ToList();
            }
        }

        private static bool IsUnclaimed(SocialNotification notification, DateTimeOffset? floor, Dictionary<string, long> toasted)
        {
            if (floor.HasValue && notification.CreatedAt <= floor.Value) return false;

            return !toasted.ContainsKey(ToastKeyFor(notification));
        }

        private static string ToastKeyFor(SocialNotification notification)
        {
            return notification.Id.Length > MaximumToastTagLength
                   ? notification.Id.Substring(0, MaximumToastTagLength)
                   : notification.Id;
        }

        private static Dictionary<string, long> ReadToasted()
        {
            var toasted = new Dictionary<string, long>(StringComparer.Ordinal);
            try
            {
                var stored = ApplicationData.Current.LocalSettings.Values[AppConstants.SettingSocialToastedIds] as ApplicationDataCompositeValue;
                if (stored == null) return toasted;

                foreach (var entry in stored)
                {
                    var ticks = Convert.ToInt64(entry.Value, CultureInfo.InvariantCulture);
                    if (ticks >= 0 && ticks <= DateTimeOffset.MaxValue.UtcTicks)
                    {
                        toasted[entry.Key] = ticks;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: could not read the toasted notifications", ex);
            }

            return toasted;
        }

        private static void WriteToasted(Dictionary<string, long> toasted)
        {
            var stored = new ApplicationDataCompositeValue();
            foreach (var entry in toasted)
            {
                stored[entry.Key] = entry.Value;
            }

            ApplicationData.Current.LocalSettings.Values[AppConstants.SettingSocialToastedIds] = stored;
        }

        private static DateTimeOffset? ReadWatermark()
        {
            try
            {
                var raw = ApplicationData.Current.LocalSettings.Values[AppConstants.SettingSocialToastedThrough] as string;
                DateTimeOffset parsed;
                if (!string.IsNullOrEmpty(raw) &&
                    DateTimeOffset.TryParseExact(raw, "o", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                {
                    return parsed;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: could not read the toast watermark", ex);
            }

            return null;
        }

        private static void WriteWatermark(DateTimeOffset value)
        {
            ApplicationData.Current.LocalSettings.Values[AppConstants.SettingSocialToastedThrough] =
                value.ToString("o", CultureInfo.InvariantCulture);
        }

        private static string AccountOf(UserProfile user)
        {
            return user.UserId ?? string.Empty;
        }

        internal static string ReadActiveAccount()
        {
            return AppSettings.ReadString(AppConstants.SettingSocialNotificationsAccount, null);
        }

        internal static bool IsActiveAccount(string account)
        {
            return account != null && string.Equals(ReadActiveAccount(), account, StringComparison.Ordinal);
        }

        private static async Task ShowToastAsync(SocialNotification notification, CancellationToken cancellationToken)
        {
            var item = SocialFeedItem.FromNotification(notification, true);
            if (item == null) return;

            Uri logo = null;
            if (notification.User != null)
            {
                logo = await AvatarIconService.GetToastAvatarUriAsync(notification.User.AvatarUrl, cancellationToken);
            }

            var toast = new GroupedToast
            {
                Title = item.Title,
                Body = item.IsDirect ? LocalizedStrings.Get("SocialToastDirectNoteBody") : item.Body,
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                AppLogo = logo,
                Timestamp = notification.CreatedAt,
                Group = AppConstants.SocialToastGroup,
                Tag = ToastKeyFor(notification)
            };

            var account = ReadActiveAccount();
            var note = notification.Note;
            if (IsConversation(notification) && note != null && !string.IsNullOrEmpty(note.Id) && account != null)
            {
                toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNote);
                toast.AddArgument(AppConstants.ToastArgumentNote, note.Id);
                toast.AddArgument(AppConstants.ToastArgumentAccount, account);
                toast.QuickReply = SocialToastActions.QuickReplyFor(note, account);
            }
            else if (string.Equals(notification.Type, "chatRoomInvitationReceived", StringComparison.Ordinal) && LabsService.ChatEnabled && account != null)
            {
                toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenChat);
                toast.AddArgument(AppConstants.ToastArgumentInvitations, "1");
                toast.AddArgument(AppConstants.ToastArgumentAccount, account);
            }
            else
            {
                toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNotifications);
                if (item.IsFollowRequest) toast.FollowRequest = SocialToastActions.FollowRequestFor(notification.User, account);
            }

            toast.MarkAllRead = SocialToastActions.MarkAllReadFor(account);
            LiveTileService.ShowGroupedToast(toast);
        }

        private static bool IsConversation(SocialNotification notification)
        {
            return string.Equals(notification.Type, "mention", StringComparison.Ordinal)
                   || string.Equals(notification.Type, "reply", StringComparison.Ordinal);
        }

        private static void ShowSummaryToast(int count)
        {
            var toast = new GroupedToast
            {
                Title = LocalizedStrings.Get("SocialToastSummaryTitle"),
                Body = LocalizedStrings.Format("SocialToastSummaryBodyFormat", count),
                Attribution = LocalizedStrings.Get("SocialToastAttribution"),
                Group = AppConstants.SocialToastGroup,
                Tag = "summary"
            };
            toast.AddArgument(AppConstants.ToastArgumentOpen, AppConstants.ToastOpenNotifications);
            toast.MarkAllRead = SocialToastActions.MarkAllReadFor(ReadActiveAccount());

            LiveTileService.ShowGroupedToast(toast);
        }

        private static async void ToastFromStream(SocialNotification notification)
        {
            try
            {
                if (TryClaimForToast(notification))
                {
                    await ShowToastAsync(notification, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: live toast failed", ex);
            }
        }

        #endregion

        #region Live stream

        private static async void CatchUpAfterConnect(bool reconnected)
        {
            try
            {
                await RunCheckAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNotificationService: stream connect failed", ex);
            }

            if (reconnected) Raise(Reconnected, "reconnect");
        }

        private static void OnStreamMessage(object sender, SocialStreamEventArgs e)
        {
            switch (e.Type)
            {
                case "notification":
                    {
                        var notification = SocialNotification.FromJson(e.Body);
                        if (notification != null)
                        {
                            NotificationArrived?.Invoke(null, notification);
                        }
                        break;
                    }
                case "unreadNotification":
                    {
                        var notification = SocialNotification.FromJson(e.Body);
                        if (notification != null)
                        {
                            ToastFromStream(notification);
                        }
                        ScheduleCountRefresh();
                        break;
                    }
                case "readAllNotifications":
                    ApplyUnreadCount(0);
                    break;
                case "notificationFlushed":
                    ApplyUnreadCount(0);
                    Raise(Flushed, "flush");
                    break;
                case "newChatMessage":
                    SocialChatService.ApplyFromMainChannel(SocialChatMessage.FromJson(e.Body));
                    break;
            }
        }

        #endregion
    }
}
