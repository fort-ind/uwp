using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Windows.Security.Credentials;
using Windows.UI.ViewManagement;
using Windows.Web.Http;

namespace Fort.ind_UWP
{
    public class MisskeyAuthService
    {
        public const string InstanceHost = "social.fort1nd.com";
        private const string AppName = "fort.uwp";
        private const string PhoneAppName = "fort.uwp phone";
        private const string RequestedPermissions = SocialPermissions.Requested;

        private const string GrantedPermissionsSettingKey = "MisskeyAuth.GrantedPermissions";

        private const string VaultResource = "Fort.ind.Misskey";
        private const string VaultUsernameKey = "token";

        private const string CallbackHost = "miauth-callback";
        private const string CallbackSessionParam = "session";

        private const string PendingSessionSettingKey = "MisskeyAuth.PendingSession";
        private const string PendingSessionIssuedAtSettingKey = "MisskeyAuth.PendingSessionIssuedAtUtc";
        private static readonly TimeSpan PendingSessionExpiry = TimeSpan.FromMinutes(10);

        private static readonly TimeSpan MinimumCodeLifetime = TimeSpan.FromMinutes(2);

        private const string ErrorNotApproved = "SignInErrorNotApproved";
        private const string ErrorUnreachable = "SignInErrorUnreachable";
        private const string ErrorNotFinished = "SignInErrorNotFinished";

        private const int MaximumFailedChecks = 5;
        private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2);

        private static readonly TimeSpan CheckPatience = TimeSpan.FromSeconds(12);

        private const int ChecksPerLogLine = 30;

        private const int NoViewId = -1;

        private static readonly object s_lock = new object();
        private static string s_pendingSession = null;
        private static TaskCompletionSource<bool> s_pendingCompletion = null;
        private static int s_pendingViewId = NoViewId;

        private static string s_lastHandledSession = null;

        private static string s_lostReplySession = null;

        private static string s_issuedSession = null;

        public static event EventHandler ReplyLost;

        public static event EventHandler<SignInCheck> Checked;

        private static readonly Lazy<HttpClient> s_client = new Lazy<HttpClient>(() => new HttpClient());

        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

        public static Task<MisskeyAuthResult> SignInAsync()
        {
            var signIn = Begin(Guid.NewGuid().ToString());
            return WaitForApprovalAsync(signIn, MiAuthLinks.Approve(signIn.Session, AppName, RequestedPermissions));
        }

        public static Task<MisskeyAuthResult> WaitForApprovalAsync(MisskeySignIn signIn)
        {
            return WaitForApprovalAsync(signIn, null);
        }

        public static MisskeySignIn BeginPhoneSignIn()
        {
            var pending = ReadPendingSignIn();
            return pending != null
                   && string.Equals(pending.Session, s_issuedSession, StringComparison.Ordinal)
                   && PhoneSignInCode.FromSession(pending.Session) != null
                   && pending.ExpiresAt - DateTimeOffset.UtcNow > MinimumCodeLifetime
                   ? pending
                   : Begin(PhoneSignInCode.ToSession(PhoneSignInCode.Create()));
        }

        public static Uri PhoneApprovalLink(string code)
        {
            return MiAuthLinks.Approve(PhoneSignInCode.ToSession(code), PhoneAppName, RequestedPermissions);
        }

        public static MisskeySignIn FindUnattendedSignIn()
        {
            lock (s_lock)
            {
                if (s_pendingCompletion != null) return null;
            }

            return ReadPendingSignIn();
        }

        public static bool IsReplyLost(string session)
        {
            lock (s_lock)
            {
                return session != null && string.Equals(s_lostReplySession, session, StringComparison.Ordinal);
            }
        }

        private static async Task<MisskeyAuthResult> WaitForApprovalAsync(MisskeySignIn signIn, Uri pageToOpen)
        {
            var completion = new TaskCompletionSource<bool>();
            TaskCompletionSource<bool> superseded;
            var viewId = CurrentViewId();
            lock (s_lock)
            {
                superseded = s_pendingCompletion;
                s_pendingSession = signIn.Session;
                s_pendingCompletion = completion;
                s_pendingViewId = viewId;
            }

            superseded?.TrySetResult(false);

            if (pageToOpen != null && !await TryOpenAsync(pageToOpen))
            {
                ClearPending(signIn.Session);
                return MisskeyAuthResult.Failed("SignInErrorBrowserLaunch");
            }

            AppLog.Info("MisskeyAuthService: waiting for the sign-in to be approved");

            var unanswered = new List<SignInAsk>();
            var checks = 0;
            var failedChecks = 0;
            while (true)
            {
                checks++;
                var check = new SignInAsk();
                unanswered.Add(check);
                using (var patienceCts = new CancellationTokenSource())
                {
                    await Task.WhenAny(FillAsync(check, signIn.Session), Task.Delay(CheckPatience, patienceCts.Token), completion.Task);
                    patienceCts.Cancel();
                }

                var hasEnded = completion.Task.IsCompleted;
                if (hasEnded && !await completion.Task) return Cancelled(checks);

                var completed = unanswered.Where(ask => ask.IsDone).ToList();
                foreach (var ask in completed) unanswered.Remove(ask);
                var answers = completed.Select(ask => ask.Answer).ToList();

                var approval = answers.FirstOrDefault(IsApproved);
                if (approval != null)
                {
                    AppLog.Info($"MisskeyAuthService: approved, on check {checks}");
                    var result = KeepApproval(approval);
                    ClearPending(signIn.Session);
                    return result;
                }

                if (hasEnded) return await FinishCalledBackAsync(signIn.Session, checks);

                var isAnswered = answers.Any(answer => answer != null);
                if (isAnswered && checks % ChecksPerLogLine == 1)
                {
                    AppLog.Info($"MisskeyAuthService: check {checks} says not approved yet");
                }
                else if (!isAnswered)
                {
                    AppLog.Warning($"MisskeyAuthService: check {checks} got no answer ({(check.IsDone ? "failed" : "still waiting")})");
                }

                failedChecks = isAnswered ? 0 : failedChecks + 1;
                if (!isAnswered) NoteLostReply(signIn.Session);
                Checked?.Invoke(null, new SignInCheck(signIn.Session, isAnswered));

                if (failedChecks >= MaximumFailedChecks)
                {
                    AppLog.Warning($"MisskeyAuthService: gave up after {failedChecks} checks without an answer");
                    StopWaiting(completion);
                    return MisskeyAuthResult.Failed(ErrorUnreachable);
                }

                if (DateTimeOffset.UtcNow >= signIn.ExpiresAt)
                {
                    AppLog.Warning($"MisskeyAuthService: not approved in time, after {checks} checks");
                    ClearPending(signIn.Session);
                    return MisskeyAuthResult.Failed("SignInErrorTimedOut");
                }

                using (var delayCts = new CancellationTokenSource())
                {
                    try
                    {
                        await Task.WhenAny(completion.Task, Task.Delay(CheckInterval, delayCts.Token));
                    }
                    finally
                    {
                        delayCts.Cancel();
                    }
                }

                if (completion.Task.IsCompleted)
                {
                    return await completion.Task
                           ? await FinishCalledBackAsync(signIn.Session, checks)
                           : Cancelled(checks);
                }
            }
        }

        private static MisskeyAuthResult Cancelled(int checks)
        {
            AppLog.Info($"MisskeyAuthService: stopped waiting after {checks} checks (cancelled or replaced)");
            return MisskeyAuthResult.Failed("SignInErrorCancelled");
        }

        private static Task<MisskeyAuthResult> FinishCalledBackAsync(string session, int checks)
        {
            AppLog.Info($"MisskeyAuthService: stopped waiting after {checks} checks (called back)");
            return CompleteSessionAsync(session);
        }

        private static async Task FillAsync(SignInAsk ask, string session)
        {
            ask.Answer = await AskAsync(session);
            ask.IsDone = true;
        }

        private sealed class SignInAsk
        {
            private volatile bool _isDone;

            public JObject Answer { get; set; }

            public bool IsDone
            {
                get { return _isDone; }
                set { _isDone = value; }
            }
        }

        private static async Task<bool> TryOpenAsync(Uri page)
        {
            try
            {
                return await Windows.System.Launcher.LaunchUriAsync(page);
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: launch failed", ex);
                return false;
            }
        }

        public static async Task<MisskeyAuthResult> HandleProtocolActivationAsync(Uri uri)
        {
            if (uri == null || !string.Equals(uri.Host, CallbackHost, StringComparison.OrdinalIgnoreCase))
            {
                return MisskeyAuthResult.Failed("SignInErrorUnrecognizedCallback");
            }

            var session = ExtractSessionFromCallback(uri);
            if (string.IsNullOrWhiteSpace(session))
            {
                return MisskeyAuthResult.Failed("SignInErrorMissingSession");
            }

            TaskCompletionSource<bool> completion = null;
            bool alreadyHandled = false;
            lock (s_lock)
            {
                if (s_pendingCompletion != null && string.Equals(s_pendingSession, session, StringComparison.Ordinal))
                {
                    completion = s_pendingCompletion;
                    s_pendingSession = null;
                    s_pendingCompletion = null;
                    s_lastHandledSession = session;
                }
                else if (string.Equals(s_lastHandledSession, session, StringComparison.Ordinal))
                {
                    alreadyHandled = true;
                }
            }

            if (alreadyHandled)
            {
                Debug.WriteLine("MisskeyAuthService: ignoring a repeat callback for a session already handled");
                return null;
            }

            if (completion != null)
            {
                ClearPersistedSession(session);
                completion.TrySetResult(true);
                return null;
            }

            if (!TryConsumePersistedSession(session))
            {
                return MisskeyAuthResult.Failed("SignInErrorInvalidLink");
            }

            lock (s_lock)
            {
                s_lastHandledSession = session;
            }

            return await CompleteSessionAsync(session);
        }

        public static void CancelPendingSignIn()
        {
            TaskCompletionSource<bool> completion = null;
            lock (s_lock)
            {
                completion = s_pendingCompletion;
                s_pendingSession = null;
                s_pendingCompletion = null;
            }
            ClearPersistedSession();
            completion?.TrySetResult(false);
        }

        public static bool ForgetView(int viewId)
        {
            TaskCompletionSource<bool> completion;
            lock (s_lock)
            {
                if (s_pendingCompletion == null || s_pendingViewId != viewId) return false;

                completion = s_pendingCompletion;
                s_pendingSession = null;
                s_pendingCompletion = null;
            }
            completion.TrySetResult(false);
            return true;
        }

        private static void StopWaiting(TaskCompletionSource<bool> completion)
        {
            lock (s_lock)
            {
                if (!ReferenceEquals(s_pendingCompletion, completion)) return;

                s_pendingSession = null;
                s_pendingCompletion = null;
            }
        }

        private static void NoteLostReply(string session)
        {
            lock (s_lock)
            {
                if (string.Equals(s_lostReplySession, session, StringComparison.Ordinal)) return;

                s_lostReplySession = session;
            }

            ReplyLost?.Invoke(null, EventArgs.Empty);
        }

        private static MisskeySignIn Begin(string session)
        {
            var issuedAt = DateTimeOffset.UtcNow;
            s_issuedSession = session;
            PersistPendingSession(session, issuedAt);
            return new MisskeySignIn(session, issuedAt + PendingSessionExpiry);
        }

        private static int CurrentViewId()
        {
            try
            {
                return ApplicationView.GetForCurrentView().Id;
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: no view on this thread", ex);
                return NoViewId;
            }
        }

        private static void ClearPending(string session)
        {
            lock (s_lock)
            {
                if (s_pendingSession == session)
                {
                    s_pendingSession = null;
                    s_pendingCompletion = null;
                }
            }

            ClearPersistedSession(session);
        }

        private static void PersistPendingSession(string session, DateTimeOffset issuedAt)
        {
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            values[PendingSessionSettingKey] = session;
            values[PendingSessionIssuedAtSettingKey] = issuedAt.ToString("o");
        }

        private static MisskeySignIn ReadPendingSignIn()
        {
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            var session = values[PendingSessionSettingKey] as string;
            var issuedAtRaw = values[PendingSessionIssuedAtSettingKey] as string;

            if (string.IsNullOrEmpty(session) || string.IsNullOrEmpty(issuedAtRaw)) return null;

            DateTimeOffset issuedAt;
            if (!DateTimeOffset.TryParse(issuedAtRaw, System.Globalization.CultureInfo.InvariantCulture,
                                            System.Globalization.DateTimeStyles.RoundtripKind, out issuedAt))
            {
                return null;
            }

            return DateTimeOffset.UtcNow - issuedAt > PendingSessionExpiry
                   ? null
                   : new MisskeySignIn(session, issuedAt + PendingSessionExpiry);
        }

        private static bool TryConsumePersistedSession(string session)
        {
            var pending = ReadPendingSignIn();
            if (pending == null || !string.Equals(pending.Session, session, StringComparison.Ordinal)) return false;

            ClearPersistedSession();
            return true;
        }

        private static void ClearPersistedSession()
        {
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            values.Remove(PendingSessionSettingKey);
            values.Remove(PendingSessionIssuedAtSettingKey);
        }

        private static void ClearPersistedSession(string session)
        {
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            var stored = values[PendingSessionSettingKey] as string;
            if (stored != null && !string.Equals(stored, session, StringComparison.Ordinal))
            {
                return;
            }

            ClearPersistedSession();
        }

        private static string ExtractSessionFromCallback(Uri uri)
        {
            try
            {
                if (uri == null || string.IsNullOrEmpty(uri.Query)) return null;
                Windows.Foundation.WwwFormUrlDecoder decoder = new Windows.Foundation.WwwFormUrlDecoder(uri.Query);
                foreach (var entry in decoder)
                {
                    if (string.Equals(entry.Name, CallbackSessionParam, StringComparison.OrdinalIgnoreCase))
                    {
                        return entry.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: failed to parse callback URI", ex);
            }
            return null;
        }

        private static async Task<MisskeyAuthResult> CompleteSessionAsync(string session)
        {
            var answer = await AskAsync(session);
            if (answer == null) return MisskeyAuthResult.Failed(ErrorUnreachable);

            return IsApproved(answer) ? KeepApproval(answer) : MisskeyAuthResult.Failed(ErrorNotApproved);
        }

        private static bool IsApproved(JObject answer)
        {
            return answer != null && SocialJson.Bool(answer, "ok").GetValueOrDefault();
        }

        private static async Task<JObject> AskAsync(string session)
        {
            try
            {
                Uri checkUri = MiAuthLinks.Check(session);
                using (HttpStringContent content = new HttpStringContent("{}", Windows.Storage.Streams.UnicodeEncoding.Utf8, "application/json"))
                using (var cts = new CancellationTokenSource(RequestTimeout))
                {
                    using (var response = await s_client.Value.PostAsync(checkUri, content).AsTask(cts.Token))
                    {
                        response.EnsureSuccessStatusCode();

                        var body = await response.Content.ReadAsStringAsync().AsTask(cts.Token);
                        return JsonText.ParseObject(body);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: check failed", ex);
                return null;
            }
        }

        private static MisskeyAuthResult KeepApproval(JObject json)
        {
            try
            {
                var token = SocialJson.String(json, "token") ?? "";
                if (string.IsNullOrWhiteSpace(token))
                {
                    AppLog.Warning("MisskeyAuthService: approved, but no token came back");
                    return MisskeyAuthResult.Spent("SignInErrorNoToken");
                }

                var profile = ParseUser(SocialJson.Object(json, "user"), false);
                if (profile == null)
                {
                    AppLog.Warning("MisskeyAuthService: approved, but no account came back");
                    return MisskeyAuthResult.Spent("SignInErrorNoAccount");
                }

                var isTokenStored = SaveToken(token);
                AppLog.Info(isTokenStored ? "MisskeyAuthService: token stored" : "MisskeyAuthService: signed in for this run only");
                return MisskeyAuthResult.Succeeded(token, profile, isTokenStored);
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: approved, but could not finish signing in", ex);
                return MisskeyAuthResult.Spent(ErrorNotFinished);
            }
        }

        public static async Task<MisskeyUserFetchResult> FetchCurrentUserAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return MisskeyUserFetchResult.Rejected();

            try
            {
                Uri uri = new Uri($"https://{InstanceHost}/api/i");
                JObject bodyJson = new JObject();
                bodyJson.Add("i", new JValue(token));

                using (HttpStringContent content = new HttpStringContent(JsonText.Write(bodyJson), Windows.Storage.Streams.UnicodeEncoding.Utf8, "application/json"))
                using (var cts = new CancellationTokenSource(RequestTimeout))
                {
                    using (var response = await s_client.Value.PostAsync(uri, content).AsTask(cts.Token))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            var status = (int)response.StatusCode;
                            if (status == 401 || status == 403)
                            {
                                AppLog.Warning($"MisskeyAuthService: /api/i rejected the token ({status})");
                                return MisskeyUserFetchResult.Rejected();
                            }

                            AppLog.Warning($"MisskeyAuthService: /api/i unavailable ({status})");
                            return MisskeyUserFetchResult.Unavailable();
                        }

                        var body = await response.Content.ReadAsStringAsync().AsTask(cts.Token);
                        var me = JsonText.ParseObject(body);
                        var profile = ParseUser(me, true);
                        return profile != null
                               ? MisskeyUserFetchResult.Succeeded(profile, SocialApiService.ReadUnreadCount(me))
                               : MisskeyUserFetchResult.Unavailable();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: /api/i failed", ex);
                return MisskeyUserFetchResult.Unavailable();
            }
        }

        public static UserProfile ParseCurrentUser(JObject me)
        {
            return ParseUser(me, true);
        }

        private static UserProfile ParseUser(JObject obj, bool viewerIsSelf)
        {
            if (obj == null) return null;

            var id = JsonString(obj, "id");
            var username = JsonString(obj, "username");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(username)) return null;

            UserProfile profile = new UserProfile();
            profile.UserId = id;
            profile.Username = username;
            profile.Host = JsonString(obj, "host");
            profile.DisplayName = JsonString(obj, "name");
            profile.Bio = JsonString(obj, "description");
            profile.AvatarUrl = JsonString(obj, "avatarUrl");
            profile.BannerUrl = JsonString(obj, "bannerUrl");
            profile.BannerBlurhash = JsonString(obj, "bannerBlurhash");
            profile.FollowersCount = JsonVisibleCount(obj, "followersCount", "followersVisibility", viewerIsSelf);
            profile.FollowingCount = JsonVisibleCount(obj, "followingCount", "followingVisibility", viewerIsSelf);

            var createdAt = JsonString(obj, "createdAt");
            DateTime parsedDate;
            if (!string.IsNullOrWhiteSpace(createdAt) &&
                DateTime.TryParse(createdAt, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out parsedDate))
            {
                profile.CreatedDate = parsedDate;
            }

            if (viewerIsSelf) profile.DetailJson = SocialUserDetail.ToCacheJson(obj);

            return profile;
        }

        private static string JsonString(JObject obj, string key)
        {
            return SocialJson.String(obj, key);
        }

        private static int? JsonVisibleCount(JObject obj, string countKey, string visibilityKey, bool viewerIsSelf)
        {
            if (!viewerIsSelf && !string.Equals(JsonString(obj, visibilityKey), "public", StringComparison.Ordinal))
            {
                return null;
            }

            JToken v;
            if (obj == null || !obj.TryGetValue(countKey, out v) || !JsonText.IsNumber(v)) return null;

            var number = (double)v;
            if (double.IsNaN(number) || number < 0 || number > int.MaxValue) return null;
            return (int)number;
        }

        #region Token Storage

        private static readonly object s_tokenLock = new object();

        private static string s_token;

        private static int s_tokenVersion;

        private static bool SaveToken(string token)
        {
            ClearToken();
            var isStored = TryStoreToken(token);
            lock (s_tokenLock)
            {
                s_tokenVersion++;
                s_token = token;
            }
            WriteGrantedPermissions(RequestedPermissions);
            return isStored;
        }

        private static bool TryStoreToken(string token)
        {
            try
            {
                PasswordVault vault = new PasswordVault();
                vault.Add(new PasswordCredential(VaultResource, VaultUsernameKey, token));
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: could not store the token", ex);
                return false;
            }
        }

        public static bool HasGrantedPermission(string permission)
        {
            try
            {
                object stamp;
                if (!Windows.Storage.ApplicationData.Current.LocalSettings.Values.TryGetValue(GrantedPermissionsSettingKey, out stamp))
                {
                    return false;
                }

                var granted = stamp as string;
                if (string.IsNullOrEmpty(granted)) return false;

                foreach (var part in granted.Split(','))
                {
                    if (string.Equals(part.Trim(), permission, StringComparison.Ordinal)) return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: could not read the granted permissions", ex);
                return false;
            }
        }

        public static void ForgetGrantedPermission(string permission)
        {
            try
            {
                object stamp;
                var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
                if (!values.TryGetValue(GrantedPermissionsSettingKey, out stamp)) return;

                var kept = ((stamp as string) ?? "").Split(',')
                                                    .Select(part => part.Trim())
                                                    .Where(part => part.Length > 0 && !string.Equals(part, permission, StringComparison.Ordinal));

                WriteGrantedPermissions(string.Join(",", kept));
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: could not update the granted permissions", ex);
            }
        }

        private static void WriteGrantedPermissions(string permissions)
        {
            try
            {
                Windows.Storage.ApplicationData.Current.LocalSettings.Values[GrantedPermissionsSettingKey] = permissions;
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: could not record the granted permissions", ex);
            }
        }

        public static string TryGetToken()
        {
            int version;
            lock (s_tokenLock)
            {
                if (s_token != null) return s_token;
                version = s_tokenVersion;
            }

            try
            {
                PasswordVault vault = new PasswordVault();
                var credential = vault.Retrieve(VaultResource, VaultUsernameKey);
                credential.RetrievePassword();
                var token = credential.Password;

                lock (s_tokenLock)
                {
                    if (version == s_tokenVersion && !string.IsNullOrEmpty(token)) s_token = token;
                }
                return token;
            }
            catch
            {
                return null;
            }
        }

        public static Task<string> TryGetTokenAsync()
        {
            lock (s_tokenLock)
            {
                if (s_token != null) return Task.FromResult(s_token);
            }

            return Task.Run(() => TryGetToken());
        }

        public static void ClearToken()
        {
            lock (s_tokenLock)
            {
                s_tokenVersion++;
                s_token = null;
            }

            try
            {
                Windows.Storage.ApplicationData.Current.LocalSettings.Values.Remove(GrantedPermissionsSettingKey);
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: could not forget the granted permissions", ex);
            }

            try
            {
                PasswordVault vault = new PasswordVault();
                var credential = vault.Retrieve(VaultResource, VaultUsernameKey);
                vault.Remove(credential);
            }
            catch (Exception ex)
            {
                AppLog.Error("MisskeyAuthService: no stored token removed", ex);
            }
        }

        #endregion
    }

    public sealed class MisskeySignIn
    {
        public MisskeySignIn(string session, DateTimeOffset expiresAt)
        {
            Session = session;
            ExpiresAt = expiresAt;
        }

        public string Session { get; }

        public DateTimeOffset ExpiresAt { get; }
    }

    public sealed class SignInCheck : EventArgs
    {
        public SignInCheck(string session, bool isAnswered)
        {
            Session = session;
            IsAnswered = isAnswered;
        }

        public string Session { get; }

        public bool IsAnswered { get; }
    }

    public class MisskeyAuthResult
    {
        public bool Success { get; set; }

        public string ErrorKey { get; set; }

        public string ErrorMessage
        {
            get { return string.IsNullOrEmpty(ErrorKey) ? null : LocalizedStrings.Get(ErrorKey); }
        }

        public string Token { get; set; }
        public UserProfile Profile { get; set; }

        public bool CodeSpent { get; set; }

        public bool IsTokenStored { get; set; }

        private MisskeyAuthResult()
        {
        }

        public static MisskeyAuthResult Failed(string errorKey)
        {
            return new MisskeyAuthResult { Success = false, ErrorKey = errorKey };
        }

        public static MisskeyAuthResult Spent(string errorKey)
        {
            return new MisskeyAuthResult { Success = false, ErrorKey = errorKey, CodeSpent = true };
        }

        public static MisskeyAuthResult Succeeded(string token, UserProfile profile, bool isTokenStored)
        {
            return new MisskeyAuthResult { Success = true, Token = token, Profile = profile, IsTokenStored = isTokenStored };
        }
    }

    public class MisskeyUserFetchResult
    {
        public UserProfile Profile { get; set; }

        public bool TokenRejected { get; set; }

        public int? UnreadNotificationsCount { get; set; }

        private MisskeyUserFetchResult()
        {
        }

        public static MisskeyUserFetchResult Succeeded(UserProfile profile, int? unreadNotificationsCount)
        {
            return new MisskeyUserFetchResult { Profile = profile, UnreadNotificationsCount = unreadNotificationsCount };
        }

        public static MisskeyUserFetchResult Rejected()
        {
            return new MisskeyUserFetchResult { TokenRejected = true };
        }

        public static MisskeyUserFetchResult Unavailable()
        {
            return new MisskeyUserFetchResult();
        }
    }
}
