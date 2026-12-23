using System;
using System.Linq;
using System.Threading.Tasks;

namespace Fort.ind_UWP
{
    public class ProfileService
    {
        public static UserProfile CurrentUser { get; set; }

        public static event EventHandler<bool> AuthStateChanged;

        public static event EventHandler SignedIn;

        private static readonly object s_signInLock = new object();

        private static Task<LoginResult> s_signInInFlight;

        private static string s_signInInFlightSession;

        private static readonly object s_refreshLock = new object();

        private static Task s_refreshInFlight;

        private static string s_refreshInFlightToken;

        private static DateTime? s_lastRefreshUtc;

        private const int MaximumAutoRefreshMinutes = 24 * 60;

        public static bool AutoRefreshEnabled
        {
            get { return AppSettings.ReadBool(AppConstants.SettingProfileAutoRefresh, true); }
            set { AppSettings.Write(AppConstants.SettingProfileAutoRefresh, value); }
        }

        public static int AutoRefreshMinutes
        {
            get
            {
                var minutes = AppSettings.ReadInt(AppConstants.SettingProfileRefreshMinutes, AppConstants.DefaultProfileRefreshMinutes);
                return minutes >= 0 && minutes <= MaximumAutoRefreshMinutes
                       ? minutes
                       : AppConstants.DefaultProfileRefreshMinutes;
            }
            set { AppSettings.Write(AppConstants.SettingProfileRefreshMinutes, value); }
        }

        public static async Task<LoginResult> LoginWithMisskeyAsync()
        {
            return await FinishSignInAsync(await MisskeyAuthService.SignInAsync());
        }

        public static Task<LoginResult> WaitForSignInAsync(MisskeySignIn signIn)
        {
            lock (s_signInLock)
            {
                if (s_signInInFlight == null
                    || s_signInInFlight.IsCompleted
                    || !string.Equals(s_signInInFlightSession, signIn.Session, StringComparison.Ordinal))
                {
                    s_signInInFlightSession = signIn.Session;
                    s_signInInFlight = WaitForSignInCoreAsync(signIn);
                }

                return s_signInInFlight;
            }
        }

        public static async void ResumeSignInInBackground()
        {
            try
            {
                var signIn = MisskeyAuthService.FindUnattendedSignIn();
                if (signIn != null) await WaitForSignInAsync(signIn);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfileService: could not resume the sign-in", ex);
            }
        }

        private static async Task<LoginResult> WaitForSignInCoreAsync(MisskeySignIn signIn)
        {
            return await FinishSignInAsync(await MisskeyAuthService.WaitForApprovalAsync(signIn));
        }

        private static async Task<LoginResult> FinishSignInAsync(MisskeyAuthResult result)
        {
            if (!result.Success)
            {
                return new LoginResult(false, result.ErrorMessage) { CodeSpent = result.CodeSpent };
            }

            await ApplySignInResultAsync(result);
            return new LoginResult(true, null, result.Profile);
        }

        public static async Task<bool> ApplySignInResultAsync(MisskeyAuthResult result)
        {
            if (result == null || !result.Success) return false;

            s_lastRefreshUtc = null;
            CurrentUser = result.Profile;
            var saving = LocalStorageService.SaveProfileAsync(result.Profile);

            RaiseSignedIn();
            RaiseAuthStateChanged(true);
            AppLog.Info("ProfileService: signed in");

            LiveTileService.SendToast(LocalizedStrings.Get("SignInToastTitle"),
                                      LocalizedStrings.Format(result.IsTokenStored ? "SignInToastBodyFormat" : "SignInToastNotKeptFormat",
                                                              DisplayNameOf(result.Profile)));
            await saving;

            if (!result.Profile.FollowersCount.HasValue || !result.Profile.FollowingCount.HasValue)
            {
                RefreshCurrentUserInBackground(result.Token);
            }

            return true;
        }

        private static void RaiseSignedIn()
        {
            try
            {
                SignedIn?.Invoke(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfileService: a sign-in handler failed", ex);
            }
        }

        private static void RaiseAuthStateChanged(bool isSignedIn)
        {
            var handlers = AuthStateChanged;
            if (handlers == null) return;

            foreach (var handler in handlers.GetInvocationList().Cast<EventHandler<bool>>())
            {
                try
                {
                    handler(null, isSignedIn);
                }
                catch (Exception ex)
                {
                    AppLog.Error("ProfileService: a sign-in state handler failed", ex);
                }
            }
        }

        public static Task LogoutAsync()
        {
            return LogoutAsync(false);
        }

        private static async Task LogoutAsync(bool tokenRejected)
        {
            var name = CurrentUser != null ? DisplayNameOf(CurrentUser) : "";
            var account = CurrentUser != null ? CurrentUser.UserId : null;
            CurrentUser = null;
            s_lastRefreshUtc = null;
            MisskeyAuthService.ClearToken();
            await LocalStorageService.ClearProfileAsync();
            RaiseAuthStateChanged(false);

            if (tokenRejected)
            {
                LiveTileService.SendToast(LocalizedStrings.Get("SessionExpiredToastTitle"),
                                          LocalizedStrings.Get("SessionExpiredToastBody"));
            }
            else if (!string.IsNullOrEmpty(name))
            {
                LiveTileService.SendToast(LocalizedStrings.Get("SignOutToastTitle"),
                                          LocalizedStrings.Format("SignOutToastBodyFormat", name));
            }

            if (!tokenRejected)
            {
                try
                {
                    await SocialDraftService.ForgetAccountAsync(account);
                }
                catch (Exception ex)
                {
                    AppLog.Error("ProfileService: could not forget the account's drafts", ex);
                }
            }
        }

        private static string DisplayNameOf(UserProfile profile)
        {
            return string.IsNullOrWhiteSpace(profile.DisplayName) ? profile.Username : profile.DisplayName;
        }

        public static async Task ResetAppDataAsync()
        {
            MisskeyAuthService.ClearToken();
            CurrentUser = null;
            s_lastRefreshUtc = null;
            LiveTileService.ClearTile();
            LiveTileService.ClearBadge();
            await LocalStorageService.ResetAllAppDataAsync();

            try
            {
                await MediaCacheService.ClearAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfileService: media cache clear during reset failed", ex);
            }

            AvatarIconService.InvalidateCache();

            FavoritesService.ResetForAppDataWipe();
            SocialDraftService.ResetForAppDataWipe();

            RaiseAuthStateChanged(false);
        }

        public static async Task<bool> TryRestoreSessionAsync()
        {
            try
            {
                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token))
                {
                    return false;
                }

                var cached = await LocalStorageService.LoadProfileAsync();
                if (cached == null)
                {
                    var fetched = await MisskeyAuthService.FetchCurrentUserAsync(token);
                    if (!string.Equals(await MisskeyAuthService.TryGetTokenAsync(), token, StringComparison.Ordinal))
                    {
                        return CurrentUser != null;
                    }

                    if (fetched.Profile == null)
                    {
                        if (fetched.TokenRejected)
                        {
                            await LogoutAsync(true);
                        }
                        return false;
                    }

                    s_lastRefreshUtc = DateTime.UtcNow;
                    CurrentUser = fetched.Profile;
                    await LocalStorageService.SaveProfileAsync(fetched.Profile);
                    RaiseAuthStateChanged(true);
                    return true;
                }

                if (CurrentUser != null) return true;

                CurrentUser = cached;
                RaiseAuthStateChanged(true);

                RefreshCurrentUserInBackground(token);

                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("TryRestoreSessionAsync failed", ex);
                return false;
            }
        }

        public static async void RefreshOnProfileVisit()
        {
            try
            {
                if (CurrentUser == null || !AutoRefreshEnabled) return;

                var last = s_lastRefreshUtc;
                if (last.HasValue && DateTime.UtcNow - last.Value < TimeSpan.FromMinutes(AutoRefreshMinutes))
                {
                    return;
                }

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                await RefreshCurrentUserAsync(token);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfileService: profile visit refresh failed", ex);
            }
        }

        public static async void RefreshNow()
        {
            try
            {
                if (CurrentUser == null) return;

                var token = await MisskeyAuthService.TryGetTokenAsync();
                if (string.IsNullOrEmpty(token)) return;

                await RefreshCurrentUserAsync(token);
            }
            catch (Exception ex)
            {
                AppLog.Error("ProfileService: immediate refresh failed", ex);
            }
        }

        private static async void RefreshCurrentUserInBackground(string token)
        {
            try
            {
                await RefreshCurrentUserAsync(token);
            }
            catch (Exception ex)
            {
                AppLog.Error("RefreshCurrentUserInBackground failed", ex);
            }
        }

        private static Task RefreshCurrentUserAsync(string token)
        {
            lock (s_refreshLock)
            {
                if (s_refreshInFlight == null
                    || s_refreshInFlight.IsCompleted
                    || !string.Equals(s_refreshInFlightToken, token, StringComparison.Ordinal))
                {
                    s_refreshInFlightToken = token;
                    s_refreshInFlight = RefreshCurrentUserCoreAsync(token);
                }

                return s_refreshInFlight;
            }
        }

        private static async Task RefreshCurrentUserCoreAsync(string token)
        {
            var fetched = await MisskeyAuthService.FetchCurrentUserAsync(token);

            if (!string.Equals(await MisskeyAuthService.TryGetTokenAsync(), token, StringComparison.Ordinal))
            {
                return;
            }

            if (fetched.TokenRejected)
            {
                AppLog.Warning("ProfileService: stored token was rejected; signing out");
                await LogoutAsync(true);
                return;
            }

            if (fetched.Profile == null) return;

            await ApplyFetchedProfileAsync(fetched.Profile);
            SocialNotificationService.OfferUnreadCount(fetched.Profile.UserId, fetched.UnreadNotificationsCount);
        }

        public static async Task OfferRefreshedProfileAsync(string token, UserProfile fetched)
        {
            if (fetched == null || !AutoRefreshEnabled) return;

            var current = CurrentUser;
            if (current == null || !string.Equals(current.UserId, fetched.UserId, StringComparison.Ordinal)) return;

            if (!string.Equals(await MisskeyAuthService.TryGetTokenAsync(), token, StringComparison.Ordinal))
            {
                return;
            }

            await ApplyFetchedProfileAsync(fetched);
        }

        public static async Task ApplyOwnUpdateAsync(string token, UserProfile updated)
        {
            if (updated == null) return;

            var current = CurrentUser;
            if (current == null || !string.Equals(current.UserId, updated.UserId, StringComparison.Ordinal)) return;

            if (!string.Equals(await MisskeyAuthService.TryGetTokenAsync(), token, StringComparison.Ordinal))
            {
                return;
            }

            await ApplyFetchedProfileAsync(updated);
        }

        private static async Task ApplyFetchedProfileAsync(UserProfile fetched)
        {
            var current = CurrentUser;
            if (current == null) return;

            s_lastRefreshUtc = DateTime.UtcNow;

            if (HasSameAccountDetails(current, fetched)) return;

            CurrentUser = fetched;
            await LocalStorageService.SaveProfileAsync(fetched);

            if (CurrentUser == null)
            {
                await LocalStorageService.ClearProfileAsync();
                return;
            }

            if (!ReferenceEquals(CurrentUser, fetched)) return;

            RaiseAuthStateChanged(true);
        }

        private static bool HasSameAccountDetails(UserProfile current, UserProfile fetched)
        {
            if (current == null || fetched == null) return false;

            return string.Equals(current.UserId, fetched.UserId, StringComparison.Ordinal)
                   && string.Equals(current.Username, fetched.Username, StringComparison.Ordinal)
                   && string.Equals(current.Host, fetched.Host, StringComparison.Ordinal)
                   && string.Equals(current.DisplayName, fetched.DisplayName, StringComparison.Ordinal)
                   && string.Equals(current.Bio, fetched.Bio, StringComparison.Ordinal)
                   && string.Equals(current.AvatarUrl, fetched.AvatarUrl, StringComparison.Ordinal)
                   && string.Equals(current.BannerUrl, fetched.BannerUrl, StringComparison.Ordinal)
                   && string.Equals(current.BannerBlurhash, fetched.BannerBlurhash, StringComparison.Ordinal)
                   && current.FollowersCount == fetched.FollowersCount
                   && current.FollowingCount == fetched.FollowingCount
                   && current.CreatedDate.Ticks == fetched.CreatedDate.Ticks
                   && string.Equals(current.DetailJson, fetched.DetailJson, StringComparison.Ordinal);
        }
    }

    public class LoginResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public UserProfile Profile { get; set; }
        public bool CodeSpent { get; set; }

        public LoginResult(bool success, string message, UserProfile profile = null)
        {
            this.Success = success;
            this.Message = message;
            this.Profile = profile;
        }
    }
}
