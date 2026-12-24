using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

namespace Fort.ind_UWP
{
    public sealed class UpdateService
    {
        private UpdateService()
        {
        }

        public const string LatestReleasePageUrl = "https://github.com/fort-ind/uwp/releases/latest";

        private static readonly Uri LatestReleaseApiUri = new Uri("https://api.github.com/repos/fort-ind/uwp/releases/latest");

        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

        private static readonly TimeSpan AutomaticCheckInterval = TimeSpan.FromHours(AppConstants.UpdateCheckIntervalHours);

        private static readonly Lazy<HttpClient> s_client = new Lazy<HttpClient>(CreateClient);

        private static HttpClient CreateClient()
        {
            var filter = new HttpBaseProtocolFilter();
            filter.CacheControl.ReadBehavior = HttpCacheReadBehavior.NoCache;
            filter.CacheControl.WriteBehavior = HttpCacheWriteBehavior.NoCache;

            var client = new HttpClient(filter);

            client.DefaultRequestHeaders.UserAgent.TryParseAdd(AppConstants.UserAgent);

            client.DefaultRequestHeaders.Accept.TryParseAdd("application/vnd.github+json");

            return client;
        }

        public static bool AutomaticChecksEnabled
        {
            get { return AppSettings.ReadBool(AppConstants.SettingCheckForUpdates, true); }
            set { AppSettings.Write(AppConstants.SettingCheckForUpdates, value); }
        }

        public static async Task<UpdateCheckResult> CheckNowAsync()
        {
            var installed = InstalledVersion();
            if (installed == null) return UpdateCheckResult.Failed();

            var release = await FetchLatestReleaseAsync();
            if (release == null) return UpdateCheckResult.Failed();

            var latest = release.Version;
            RememberLatest(latest);

            return latest > installed || (IsDevelopmentCopy && latest == installed)
                   ? UpdateCheckResult.Available(latest)
                   : UpdateCheckResult.UpToDate(latest);
        }

        public static async Task<Version> GetUpdateToOfferAsync()
        {
            if (!AutomaticChecksEnabled) return null;

            var installed = InstalledVersion();
            if (installed == null) return null;

            Version latest = null;
            if (IsAutomaticCheckDue())
            {
                var release = await FetchLatestReleaseAsync();
                if (release != null)
                {
                    latest = release.Version;
                    RememberLatest(latest);
                }
            }

            if (latest == null)
            {
                latest = ReadVersionSetting(AppConstants.SettingUpdateLatestVersion);
            }

            if (latest == null || latest <= installed) return null;

            var dismissed = ReadVersionSetting(AppConstants.SettingUpdateDismissedVersion);
            if (dismissed != null && latest <= dismissed) return null;

            return latest;
        }

        public static bool IsMajorUpgrade(Version latest)
        {
            var installed = InstalledVersion();
            return latest != null && installed != null && latest.Major > installed.Major;
        }

        public static void Dismiss(Version version)
        {
            if (version == null) return;

            AppSettings.Write(AppConstants.SettingUpdateDismissedVersion, version.ToString());
        }

        public static bool IsDevelopmentCopy
        {
            get
            {
                try
                {
                    return Windows.ApplicationModel.Package.Current.IsDevelopmentMode;
                }
                catch (Exception ex)
                {
                    AppLog.Error("UpdateService: could not tell whether this is a development copy", ex);
                    return false;
                }
            }
        }

        public static Version InstalledVersion()
        {
            try
            {
                var v = Windows.ApplicationModel.Package.Current.Id.Version;
                return new Version(v.Major, v.Minor, v.Build, v.Revision);
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateService: could not read the installed version", ex);
                return null;
            }
        }

        public static async Task<UpdateRelease> FetchLatestReleaseAsync()
        {
            try
            {
                using (var cts = new CancellationTokenSource(RequestTimeout))
                using (var response = await s_client.Value.GetAsync(LatestReleaseApiUri).AsTask(cts.Token))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        AppLog.Warning($"UpdateService: latest release request returned {(int)response.StatusCode}");
                        return null;
                    }

                    return UpdateRelease.Parse(await response.Content.ReadAsStringAsync().AsTask(cts.Token));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateService: latest release check failed", ex);
                return null;
            }
        }

        public static DateTimeOffset? LastChecked
        {
            get { return ReadTimeSetting(AppConstants.SettingUpdateLastCheckedUtc); }
        }

        private static bool IsAutomaticCheckDue()
        {
            var lastChecked = LastChecked;
            if (!lastChecked.HasValue) return true;

            var age = DateTimeOffset.UtcNow - lastChecked.Value;
            return age < TimeSpan.Zero || age >= AutomaticCheckInterval;
        }

        private static void RememberLatest(Version latest)
        {
            AppSettings.Write(AppConstants.SettingUpdateLatestVersion, latest.ToString());
            WriteTimeSetting(AppConstants.SettingUpdateLastCheckedUtc);
        }

        public static DateTimeOffset? ReadTimeSetting(string key)
        {
            var raw = AppSettings.ReadString(key, null);

            DateTimeOffset parsed;
            return !string.IsNullOrEmpty(raw) &&
                   DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed)
                   ? parsed
                   : (DateTimeOffset?)null;
        }

        public static void WriteTimeSetting(string key)
        {
            AppSettings.Write(key, DateTimeOffset.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        }

        public static Version ReadVersionSetting(string key)
        {
            var raw = AppSettings.ReadString(key, null);

            Version parsed;
            return !string.IsNullOrEmpty(raw) && Version.TryParse(raw, out parsed) ? parsed : null;
        }
    }

    public enum UpdateCheckOutcome
    {
        UpToDate,
        UpdateAvailable,
        Failed
    }

    public sealed class UpdateCheckResult
    {
        private UpdateCheckResult(UpdateCheckOutcome outcome, Version latestVersion)
        {
            Outcome = outcome;
            LatestVersion = latestVersion;
        }

        public UpdateCheckOutcome Outcome { get; private set; }

        public Version LatestVersion { get; private set; }

        internal static UpdateCheckResult Available(Version latest)
        {
            return new UpdateCheckResult(UpdateCheckOutcome.UpdateAvailable, latest);
        }

        internal static UpdateCheckResult UpToDate(Version latest)
        {
            return new UpdateCheckResult(UpdateCheckOutcome.UpToDate, latest);
        }

        internal static UpdateCheckResult Failed()
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Failed, null);
        }
    }
}
