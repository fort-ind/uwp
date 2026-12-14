using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Windows.Storage.Streams;
using Windows.Web;
using Windows.Web.Http;
using Windows.Web.Http.Headers;

namespace Fort.ind_UWP
{
    public enum SocialApiStatus
    {
        Ok,
        PermissionDenied,
        TokenRejected,
        Refused,
        Unreachable,
        RateLimited,
        Failed
    }

    public enum SocialUserNotesTab
    {
        Notes,
        Replies,
        Media,
        Favorites,
        Featured,
        Reactions
    }

    public enum SocialTimeline
    {
        Home,
        Following,
        Local,
        Global,
        List,
        Antenna,
        Social
    }

    public enum SocialFollowList
    {
        Following,
        Followers,
        Requests
    }

    public sealed class SocialFollowEntry
    {
        public SocialFollowEntry(string id, SocialUserDetail user)
        {
            Id = id;
            User = user;
        }

        public string Id { get; private set; }

        public SocialUserDetail User { get; private set; }
    }

    public enum SocialModerationList
    {
        Muted,
        RenoteMuted,
        Blocked
    }

    public sealed class SocialModerationEntry
    {
        public SocialModerationEntry(string id, SocialUserDetail user, DateTimeOffset? expiresAt)
        {
            Id = id;
            User = user;
            ExpiresAt = expiresAt;
        }

        public string Id { get; private set; }

        public SocialUserDetail User { get; private set; }

        public DateTimeOffset? ExpiresAt { get; private set; }
    }

    public sealed class SocialFavoriteEntry
    {
        public SocialFavoriteEntry(string id, SocialNote note)
        {
            Id = id;
            Note = note;
        }

        public string Id { get; private set; }

        public SocialNote Note { get; private set; }
    }

    public sealed class SocialUserReactionEntry
    {
        public SocialUserReactionEntry(string id, string reaction, SocialNote note)
        {
            Id = id;
            Reaction = reaction;
            Note = note;
        }

        public string Id { get; private set; }

        public string Reaction { get; private set; }

        public SocialNote Note { get; private set; }
    }

    public sealed class SocialAchievement
    {
        public SocialAchievement(string name, DateTimeOffset unlockedAt)
        {
            Name = name;
            UnlockedAt = unlockedAt;
        }

        public string Name { get; private set; }

        public DateTimeOffset UnlockedAt { get; private set; }
    }

    public sealed class SocialNoteState
    {
        public SocialNoteState(bool isFavorited, bool isMutedThread)
        {
            IsFavorited = isFavorited;
            IsMutedThread = isMutedThread;
        }

        public bool IsFavorited { get; private set; }

        public bool IsMutedThread { get; private set; }

        public SocialNoteState WithFavorited(bool value)
        {
            return new SocialNoteState(value, IsMutedThread);
        }

        public SocialNoteState WithMutedThread(bool value)
        {
            return new SocialNoteState(IsFavorited, value);
        }
    }

    public sealed class SocialRelation
    {
        public SocialRelation(string userId, bool isMuted, bool isRenoteMuted, bool isBlocking)
        {
            UserId = userId;
            IsMuted = isMuted;
            IsRenoteMuted = isRenoteMuted;
            IsBlocking = isBlocking;
        }

        public string UserId { get; private set; }

        public bool IsMuted { get; private set; }

        public bool IsRenoteMuted { get; private set; }

        public bool IsBlocking { get; private set; }

        public SocialRelation WithMuted(bool value)
        {
            return new SocialRelation(UserId, value, IsRenoteMuted, IsBlocking);
        }

        public SocialRelation WithRenoteMuted(bool value)
        {
            return new SocialRelation(UserId, IsMuted, value, IsBlocking);
        }

        public SocialRelation WithBlocking(bool value)
        {
            return new SocialRelation(UserId, IsMuted, IsRenoteMuted, value);
        }

        internal static SocialRelation FromJson(JObject obj)
        {
            var id = SocialJson.String(obj, "id");
            if (string.IsNullOrEmpty(id)) return null;

            return new SocialRelation(id,
                                      SocialJson.Bool(obj, "isMuted").GetValueOrDefault(),
                                      SocialJson.Bool(obj, "isRenoteMuted").GetValueOrDefault(),
                                      SocialJson.Bool(obj, "isBlocking").GetValueOrDefault());
        }
    }

    public sealed class SocialApiResult<T>
    {
        private SocialApiResult()
        {
        }

        public SocialApiStatus Status { get; private set; }

        public T Value { get; private set; }

        public string ErrorCode { get; private set; }

        public static SocialApiResult<T> Succeeded(T value)
        {
            return new SocialApiResult<T> { Status = SocialApiStatus.Ok, Value = value };
        }

        public static SocialApiResult<T> Failed(SocialApiStatus status)
        {
            return new SocialApiResult<T> { Status = status };
        }

        public static SocialApiResult<T> Failed(SocialApiStatus status, string errorCode)
        {
            return new SocialApiResult<T> { Status = status, ErrorCode = errorCode };
        }
    }

    public sealed class SocialMe
    {
        public SocialMe(int unreadCount, UserProfile profile, bool hasUnreadChat)
        {
            UnreadCount = unreadCount;
            Profile = profile;
            HasUnreadChat = hasUnreadChat;
        }

        public int UnreadCount { get; }

        public UserProfile Profile { get; }

        public bool HasUnreadChat { get; }
    }

    public static class SocialApiService
    {
        private const string PermissionDeniedCode = "PERMISSION_DENIED";

        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

        private static readonly TimeSpan UploadTimeout = TimeSpan.FromMinutes(5);

        private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(2);

        private const string RateLimitCode = "RATE_LIMIT_EXCEEDED";

        private const string RateLimitClearHeader = "X-RateLimit-Clear";

        private const int ServerDetailMaxLength = 300;

        private const double MaxUnixMilliseconds = 253402300799999;

        private static readonly TimeSpan DefaultHoldOff = TimeSpan.FromSeconds(5);

        private static readonly TimeSpan MinimumHoldOff = TimeSpan.FromSeconds(1);

        private static readonly TimeSpan MaximumHoldOff = TimeSpan.FromMinutes(2);

        private static readonly object s_holdOffGate = new object();

        private static readonly Dictionary<string, DateTime> s_heldOffUntil = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        private static readonly Lazy<HttpClient> s_client = new Lazy<HttpClient>(CreateClient);

        public static string ConnectionMessageKey(SocialApiStatus status)
        {
            switch (status)
            {
                case SocialApiStatus.Unreachable:
                    return "SocialErrorUnreachable";
                case SocialApiStatus.RateLimited:
                    return "SocialErrorRateLimited";
                default:
                    return null;
            }
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.TryParseAdd(AppConstants.UserAgent);

            return client;
        }

        public static async Task<IBuffer> DownloadMediaAsync(Uri uri, CancellationToken cancellationToken)
        {
            try
            {
                using (var timeout = new CancellationTokenSource(DownloadTimeout))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken))
                using (var response = await s_client.Value.GetAsync(uri).AsTask(linked.Token))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        AppLog.Warning($"SocialApiService: a media download answered {(int)response.StatusCode}");
                        return null;
                    }

                    return await response.Content.ReadAsBufferAsync().AsTask(linked.Token);
                }
            }
            catch (Exception ex)
            {
                if (cancellationToken.IsCancellationRequested) throw;

                AppLog.Error("SocialApiService: a media download failed", ex);
                return null;
            }
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNotification>>> GetNotificationsAsync(
            string token, string untilId, int limit, bool markAsRead, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("markAsRead", new JValue(markAsRead));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("i/notifications", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialNotification>>.Failed(response.Status);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialNotification>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            return SocialApiResult<IReadOnlyList<SocialNotification>>.Succeeded(
                await Task.Run(() => SocialNotification.ListFromJson(array)));
        }

        public static Task<SocialApiResult<bool>> FlushNotificationsAsync(string token, CancellationToken cancellationToken)
        {
            return ActionAsync("notifications/flush", token, new JObject(), cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNoteVersion>>> GetNoteVersionsAsync(
            string token, string noteId, CancellationToken cancellationToken)
        {
            var response = await PostOptionalTokenAsync("notes/versions", token, NoteBody(noteId), cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialNoteVersion>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialNoteVersion>>.Failed(SocialApiStatus.Failed);
            }

            return SocialApiResult<IReadOnlyList<SocialNoteVersion>>.Succeeded(SocialNoteVersion.ListFromJson((JArray)response.Value));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetMentionsAsync(
            string token, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("notes/mentions", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialNote>>.Failed(response.Status);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialNote>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            return SocialApiResult<IReadOnlyList<SocialNote>>.Succeeded(
                await Task.Run(() => SocialNote.ListFromJson(array)));
        }

        public static async Task<SocialApiResult<SocialMe>> GetMeAsync(string token, CancellationToken cancellationToken)
        {
            var response = await PostAsync("i", token, new JObject(), cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialMe>.Failed(response.Status);
            }

            if (response.Value.Type != JTokenType.Object)
            {
                return SocialApiResult<SocialMe>.Failed(SocialApiStatus.Failed);
            }

            var me = (JObject)response.Value;
            var count = ReadUnreadCount(me);
            if (!count.HasValue) return SocialApiResult<SocialMe>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<SocialMe>.Succeeded(new SocialMe(count.Value, MisskeyAuthService.ParseCurrentUser(me),
                                                                    SocialJson.Bool(me, "hasUnreadChatMessages").GetValueOrDefault()));
        }

        public static async Task<SocialApiResult<UserProfile>> UpdateProfileAsync(string token, JObject changes, CancellationToken cancellationToken)
        {
            var response = await PostAsync("i/update", token, changes ?? new JObject(), cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<UserProfile>.Failed(response.Status, response.ErrorCode);
            }

            var profile = response.Value.Type == JTokenType.Object
                          ? MisskeyAuthService.ParseCurrentUser((JObject)response.Value)
                          : null;
            return profile == null
                   ? SocialApiResult<UserProfile>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<UserProfile>.Succeeded(profile);
        }

        public static int? ReadUnreadCount(JObject me)
        {
            JToken value;
            if (me == null || !me.TryGetValue("unreadNotificationsCount", out value) || !JsonText.IsNumber(value)) return null;

            var number = (double)value;
            if (double.IsNaN(number) || number < 0) return null;

            return number > int.MaxValue ? int.MaxValue : (int)number;
        }

        public static Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetTimelineAsync(
            string token, SocialTimeline timeline, string sourceId, string untilId, int limit, CancellationToken cancellationToken)
        {
            return GetTimelineAsync(token, timeline, sourceId, SocialTimelineFilter.Default, null, untilId, limit, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetTimelineAsync(
            string token, SocialTimeline timeline, string sourceId, SocialTimelineFilter filter, string sinceId, string untilId,
            int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(sinceId))
            {
                body.Add("sinceId", new JValue(sinceId));
            }
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }
            (filter ?? SocialTimelineFilter.Default).AddTo(body, timeline);

            switch (timeline)
            {
                case SocialTimeline.List:
                    body.Add("listId", new JValue(sourceId ?? ""));
                    return await NotesFromAsync(await PostAsync("notes/user-list-timeline", token, body, cancellationToken));
                case SocialTimeline.Antenna:
                    body.Add("antennaId", new JValue(sourceId ?? ""));
                    return await NotesFromAsync(await PostAsync("antennas/notes", token, body, cancellationToken));
                case SocialTimeline.Following:
                    return await NotesFromAsync(await PostAsync("notes/following", token, body, cancellationToken));
                case SocialTimeline.Local:
                    return await NotesFromAsync(await PostOptionalTokenAsync("notes/local-timeline", token, body, cancellationToken));
                case SocialTimeline.Social:
                    return await NotesFromAsync(await PostAsync("notes/hybrid-timeline", token, body, cancellationToken));
                case SocialTimeline.Global:
                    return await NotesFromAsync(await PostOptionalTokenAsync("notes/global-timeline", token, body, cancellationToken));
                default:
                    return await NotesFromAsync(await PostAsync("notes/timeline", token, body, cancellationToken));
            }
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetTagNotesAsync(
            string token, string tag, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("tag", new JValue(tag ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            return await NotesFromAsync(await PostOptionalTokenAsync("notes/search-by-tag", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialHashtag>>> GetPopularHashtagsAsync(
            int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("sort", new JValue("+mentionedUsers"));

            var response = await PostOptionalTokenAsync("hashtags/list", null, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialHashtag>>.Failed(response.Status, response.ErrorCode);
            }

            return response.Value.Type == JTokenType.Array
                   ? SocialApiResult<IReadOnlyList<SocialHashtag>>.Succeeded(SocialHashtag.ListFromJson((JArray)response.Value))
                   : SocialApiResult<IReadOnlyList<SocialHashtag>>.Failed(SocialApiStatus.Failed);
        }

        public static Task<SocialApiResult<IReadOnlyList<SocialAnnouncement>>> GetAnnouncementsAsync(
            string token, int limit, CancellationToken cancellationToken)
        {
            return GetAnnouncementsAsync(token, true, null, limit, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialAnnouncement>>> GetAnnouncementsAsync(
            string token, bool isActive, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("isActive", new JValue(isActive));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostOptionalTokenAsync("announcements", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialAnnouncement>>.Failed(response.Status, response.ErrorCode);
            }

            return response.Value.Type == JTokenType.Array
                   ? SocialApiResult<IReadOnlyList<SocialAnnouncement>>.Succeeded(SocialAnnouncement.ListFromJson((JArray)response.Value))
                   : SocialApiResult<IReadOnlyList<SocialAnnouncement>>.Failed(SocialApiStatus.Failed);
        }

        public static async Task<SocialApiResult<bool>> ReadAnnouncementAsync(
            string token, string announcementId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("announcementId", new JValue(announcementId ?? ""));

            var response = await PostAsync("i/read-announcement", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetUserNotesAsync(
            string token, string userId, SocialUserNotesTab tab, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("limit", new JValue(limit));
            if (tab == SocialUserNotesTab.Featured)
            {
                if (!string.IsNullOrEmpty(untilId)) body.Add("untilId", new JValue(untilId));
                return await NotesFromAsync(await PostOptionalTokenAsync("users/featured-notes", token, body, cancellationToken));
            }

            body.Add("withReplies", new JValue(tab == SocialUserNotesTab.Replies));
            body.Add("withFiles", new JValue(tab == SocialUserNotesTab.Media));
            body.Add("withRenotes", new JValue(tab != SocialUserNotesTab.Media));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            return await NotesFromAsync(await PostAsync("users/notes", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialUserReactionEntry>>> GetUserReactionsAsync(
            string token, string userId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostOptionalTokenAsync("users/reactions", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialUserReactionEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialUserReactionEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialUserReactionEntry>();
            foreach (var reaction in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(reaction, "id");
                var type = SocialJson.String(reaction, "type");
                var note = SocialNote.FromJson(SocialJson.Object(reaction, "note"));
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(type) || note == null) continue;

                entries.Add(new SocialUserReactionEntry(id, type, note));
            }

            return SocialApiResult<IReadOnlyList<SocialUserReactionEntry>>.Succeeded(entries);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialAchievement>>> GetUserAchievementsAsync(
            string token, string userId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));

            var response = await PostOptionalTokenAsync("users/achievements", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialAchievement>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialAchievement>>.Failed(SocialApiStatus.Failed);
            }

            var achievements = new List<SocialAchievement>();
            foreach (var achievement in ((JArray)response.Value).OfType<JObject>())
            {
                var name = SocialJson.String(achievement, "name");
                var unlockedAt = SocialJson.Double(achievement, "unlockedAt").GetValueOrDefault(-1);
                if (string.IsNullOrEmpty(name) || unlockedAt < 0 || unlockedAt > MaxUnixMilliseconds) continue;

                achievements.Add(new SocialAchievement(name, DateTimeOffset.FromUnixTimeMilliseconds((long)unlockedAt)));
            }

            return SocialApiResult<IReadOnlyList<SocialAchievement>>.Succeeded(
                achievements.OrderByDescending(achievement => achievement.UnlockedAt).ToList());
        }

        public static async Task<SocialApiResult<SocialUserDetail>> GetUserAsync(
            string token, string userId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));

            return UserFrom(await PostAsync("users/show", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<SocialUserDetail>> GetUserByHandleAsync(
            string token, string username, string host, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("username", new JValue(username ?? ""));
            body.Add("host", string.IsNullOrWhiteSpace(host) ? JValue.CreateNull() : new JValue(host));

            return UserFrom(await PostAsync("users/show", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialFollowEntry>>> GetFollowListAsync(
            string token, string userId, SocialFollowList list, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var followers = list == SocialFollowList.Followers;
            var response = await PostAsync(followers ? "users/followers" : "users/following", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(response.Status);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialFollowEntry>();
            foreach (var following in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(following, "id");
                var person = SocialJson.Object(following, followers ? "follower" : "followee");
                var detail = person == null ? null : SocialUserDetail.FromJson(person);
                if (string.IsNullOrEmpty(id) || detail == null) continue;

                entries.Add(new SocialFollowEntry(id, detail));
            }

            return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Succeeded(entries);
        }

        public static Task<SocialApiResult<bool>> FollowAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/create", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> UnfollowAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/delete", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> CancelFollowRequestAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/requests/cancel", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> RemoveFollowerAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/invalidate", token, userId, cancellationToken);
        }

        public static async Task<SocialApiResult<bool>> UpdateFollowOptionsAsync(string token, string userId, bool notifyOnPosts, bool withReplies,
                                                                              CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("notify", new JValue(notifyOnPosts ? "normal" : "none"));
            body.Add("withReplies", new JValue(withReplies));

            var response = await PostAsync("following/update", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<bool>> UpdateMemoAsync(string token, string userId, string memo, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("memo", string.IsNullOrWhiteSpace(memo) ? JValue.CreateNull() : new JValue(memo));

            var response = await PostAsync("users/update-memo", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialWebhook>>> GetWebhooksAsync(string token, CancellationToken cancellationToken)
        {
            var response = await PostAsync("i/webhooks/list", token, new JObject(), cancellationToken);
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<IReadOnlyList<SocialWebhook>>.Failed(response.Status, response.ErrorCode);
            if (response.Value.Type != JTokenType.Array) return SocialApiResult<IReadOnlyList<SocialWebhook>>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<IReadOnlyList<SocialWebhook>>.Succeeded(SocialWebhook.ListFromJson((JArray)response.Value));
        }

        public static async Task<SocialApiResult<bool>> CreateWebhookAsync(string token, string name, string url, string secret,
                                                                           IEnumerable<string> events, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("name", new JValue(name ?? ""));
            body.Add("url", new JValue(url ?? ""));
            body.Add("secret", new JValue(secret ?? ""));
            body.Add("on", new JArray(events.Select(value => new JValue(value))));

            var response = await PostAsync("i/webhooks/create", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<bool>> UpdateWebhookAsync(string token, string webhookId, string name, string url, string secret,
                                                                           IEnumerable<string> events, bool? active, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("webhookId", new JValue(webhookId ?? ""));
            if (name != null) body.Add("name", new JValue(name));
            if (url != null) body.Add("url", new JValue(url));
            if (secret != null) body.Add("secret", new JValue(secret));
            if (events != null) body.Add("on", new JArray(events.Select(value => new JValue(value))));
            if (active.HasValue) body.Add("active", new JValue(active.GetValueOrDefault()));

            var response = await PostAsync("i/webhooks/update", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<bool>> DeleteWebhookAsync(string token, string webhookId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("webhookId", new JValue(webhookId ?? ""));

            var response = await PostAsync("i/webhooks/delete", token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialFollowEntry>>> GetSentFollowRequestsAsync(
            string token, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("following/requests/sent", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialFollowEntry>();
            foreach (var request in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(request, "id");
                var person = SocialJson.Object(request, "followee");
                var detail = person == null ? null : SocialUserDetail.FromJson(person);
                if (string.IsNullOrEmpty(id) || detail == null) continue;

                entries.Add(new SocialFollowEntry(id, detail.AsPendingRequest()));
            }

            return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Succeeded(entries);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialModerationEntry>>> GetModerationListAsync(
            string token, SocialModerationList list, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var endpoint = list == SocialModerationList.Muted ? "mute/list"
                           : list == SocialModerationList.RenoteMuted ? "renote-mute/list"
                           : "blocking/list";
            var personKey = list == SocialModerationList.Blocked ? "blockee" : "mutee";

            var response = await PostAsync(endpoint, token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialModerationEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialModerationEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialModerationEntry>();
            foreach (var record in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(record, "id");
                var person = SocialJson.Object(record, personKey);
                var detail = person == null ? null : SocialUserDetail.FromJson(person);
                if (string.IsNullOrEmpty(id) || detail == null) continue;

                var expires = SocialJson.String(record, "expiresAt");
                DateTimeOffset expiresAt = default(DateTimeOffset);
                var hasExpiry = !string.IsNullOrEmpty(expires)
                                && DateTimeOffset.TryParse(expires, System.Globalization.CultureInfo.InvariantCulture,
                                                           System.Globalization.DateTimeStyles.AssumeUniversal, out expiresAt);
                entries.Add(new SocialModerationEntry(id, detail, hasExpiry ? expiresAt : (DateTimeOffset?)null));
            }

            return SocialApiResult<IReadOnlyList<SocialModerationEntry>>.Succeeded(entries);
        }

        public static Task<SocialApiResult<bool>> AcceptFollowRequestAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/requests/accept", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> RejectFollowRequestAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("following/requests/reject", token, userId, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialFollowEntry>>> GetFollowRequestsAsync(
            string token, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("following/requests/list", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialFollowEntry>();
            foreach (var request in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(request, "id");
                var person = SocialJson.Object(request, "follower");
                var detail = person == null ? null : SocialUserDetail.FromJson(person);
                if (string.IsNullOrEmpty(id) || detail == null) continue;

                entries.Add(new SocialFollowEntry(id, detail));
            }

            return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Succeeded(entries);
        }

        public static async Task<SocialApiResult<SocialRelation>> GetRelationAsync(string token, string userId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));

            var response = await PostAsync("users/relation", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialRelation>.Failed(response.Status, response.ErrorCode);
            }

            var relation = response.Value.Type == JTokenType.Object
                           ? SocialRelation.FromJson((JObject)response.Value)
                           : null;

            return relation == null
                   ? SocialApiResult<SocialRelation>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialRelation>.Succeeded(relation);
        }

        public static Task<SocialApiResult<bool>> MuteUserAsync(string token, string userId, DateTimeOffset? expiresAt,
                                                                CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("expiresAt", expiresAt.HasValue
                                  ? new JValue(expiresAt.Value.ToUnixTimeMilliseconds())
                                  : JValue.CreateNull());

            return ActionAsync("mute/create", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> UnmuteUserAsync(string token, string userId, CancellationToken cancellationToken)
        {
            return UserActionAsync("mute/delete", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> MuteRenotesAsync(string token, string userId, bool mute, CancellationToken cancellationToken)
        {
            return UserActionAsync(mute ? "renote-mute/create" : "renote-mute/delete", token, userId, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> BlockAsync(string token, string userId, bool block, CancellationToken cancellationToken)
        {
            return UserActionAsync(block ? "blocking/create" : "blocking/delete", token, userId, cancellationToken);
        }

        private static async Task<SocialApiResult<bool>> UserActionAsync(string endpoint, string token, string userId,
                                                                        CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));

            var response = await PostAsync(endpoint, token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialCustomEmoji>>> GetEmojisAsync(CancellationToken cancellationToken)
        {
            var uri = new Uri($"https://{MisskeyAuthService.InstanceHost}/api/emojis");
            var response = await SendAsync("emojis", uri, null, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialCustomEmoji>>.Failed(response.Status);
            }

            var root = response.Value.Type == JTokenType.Object ? (JObject)response.Value : null;
            var list = SocialJson.Array(root, "emojis");
            if (list == null)
            {
                return SocialApiResult<IReadOnlyList<SocialCustomEmoji>>.Failed(SocialApiStatus.Failed);
            }

            var emojis = await Task.Run(() =>
            {
                var parsed = new List<SocialCustomEmoji>();
                parsed.AddRange(list.OfType<JObject>().Select(value => SocialCustomEmoji.FromJson(value)).Where(emoji => emoji != null));

                return parsed;
            });

            return SocialApiResult<IReadOnlyList<SocialCustomEmoji>>.Succeeded(emojis);
        }

        public static async Task<SocialApiResult<SocialNote>> GetNoteAsync(string token, string noteId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));

            var response = await PostAsync("notes/show", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialNote>.Failed(response.Status, response.ErrorCode);
            }

            var note = SocialNote.FromJsonValue(response.Value);
            return note == null
                   ? SocialApiResult<SocialNote>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialNote>.Succeeded(note);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetChildrenAsync(
            string token, string noteId, string sinceId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));
            body.Add("limit", new JValue(limit));
            body.Add("showQuotes", new JValue(false));
            body.Add("sinceId", new JValue(string.IsNullOrEmpty(sinceId) ? noteId ?? "" : sinceId));

            return await NotesFromAsync(await PostAsync("notes/children", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetConversationAsync(
            string token, string noteId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));
            body.Add("limit", new JValue(limit));

            return await NotesFromAsync(await PostAsync("notes/conversation", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetRenotesAsync(
            string token, string noteId, string untilId, int limit, CancellationToken cancellationToken)
        {
            return await GetRenotesAsync(token, noteId, null, untilId, limit, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> GetRenotesAsync(
            string token, string noteId, string userId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(userId))
            {
                body.Add("userId", new JValue(userId));
            }
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            return await NotesFromAsync(await PostAsync("notes/renotes", token, body, cancellationToken));
        }

        public static Task<SocialApiResult<bool>> ReactAsync(string token, string noteId, string reaction, CancellationToken cancellationToken)
        {
            JObject body = NoteBody(noteId);
            body.Add("reaction", new JValue(reaction ?? ""));

            return ActionAsync("notes/reactions/create", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> UnreactAsync(string token, string noteId, CancellationToken cancellationToken)
        {
            return ActionAsync("notes/reactions/delete", token, NoteBody(noteId), cancellationToken);
        }

        public static async Task<SocialApiResult<SocialNote>> RenoteAsync(string token, string noteId, string visibility, bool localOnly,
                                                                         CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("renoteId", new JValue(noteId ?? ""));
            body.Add("visibility", new JValue(visibility ?? "public"));
            body.Add("localOnly", new JValue(localOnly));

            var response = await PostAsync("notes/create", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialNote>.Failed(response.Status, response.ErrorCode);
            }

            var root = response.Value.Type == JTokenType.Object ? (JObject)response.Value : null;
            var created = SocialNote.FromJson(SocialJson.Object(root, "createdNote"));
            return created == null
                   ? SocialApiResult<SocialNote>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialNote>.Succeeded(created);
        }

        public static Task<SocialApiResult<bool>> UnrenoteAsync(string token, string noteId, CancellationToken cancellationToken)
        {
            return ActionAsync("notes/unrenote", token, NoteBody(noteId), cancellationToken);
        }

        public static Task<SocialApiResult<bool>> FavoriteAsync(string token, string noteId, bool favorite, CancellationToken cancellationToken)
        {
            return ActionAsync(favorite ? "notes/favorites/create" : "notes/favorites/delete", token, NoteBody(noteId), cancellationToken);
        }

        public static Task<SocialApiResult<bool>> MuteThreadAsync(string token, string noteId, bool mute, CancellationToken cancellationToken)
        {
            return ActionAsync(mute ? "notes/thread-muting/create" : "notes/thread-muting/delete", token, NoteBody(noteId), cancellationToken);
        }

        public static Task<SocialApiResult<bool>> PinAsync(string token, string noteId, bool pin, CancellationToken cancellationToken)
        {
            return ActionAsync(pin ? "i/pin" : "i/unpin", token, NoteBody(noteId), cancellationToken);
        }

        public static Task<SocialApiResult<bool>> DeleteNoteAsync(string token, string noteId, CancellationToken cancellationToken)
        {
            return ActionAsync("notes/delete", token, NoteBody(noteId), cancellationToken);
        }

        public static Task<SocialApiResult<bool>> VoteAsync(string token, string noteId, int choice, CancellationToken cancellationToken)
        {
            JObject body = NoteBody(noteId);
            body.Add("choice", new JValue(choice));

            return ActionAsync("notes/polls/vote", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> ReportAsync(string token, string userId, string comment, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("comment", new JValue(comment ?? ""));

            return ActionAsync("users/report-abuse", token, body, cancellationToken);
        }

        public static async Task<SocialApiResult<SocialNoteState>> GetNoteStateAsync(string token, string noteId, CancellationToken cancellationToken)
        {
            var response = await PostAsync("notes/state", token, NoteBody(noteId), cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialNoteState>.Failed(response.Status, response.ErrorCode);
            }

            var root = response.Value.Type == JTokenType.Object ? (JObject)response.Value : null;
            if (root == null) return SocialApiResult<SocialNoteState>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<SocialNoteState>.Succeeded(
                new SocialNoteState(SocialJson.Bool(root, "isFavorited").GetValueOrDefault(), SocialJson.Bool(root, "isMutedThread").GetValueOrDefault()));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialFavoriteEntry>>> GetFavoritesAsync(
            string token, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("i/favorites", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialFavoriteEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialFavoriteEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialFavoriteEntry>();
            foreach (var favorite in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(favorite, "id");
                var note = SocialNote.FromJson(SocialJson.Object(favorite, "note"));
                if (string.IsNullOrEmpty(id) || note == null) continue;

                entries.Add(new SocialFavoriteEntry(id, note));
            }

            return SocialApiResult<IReadOnlyList<SocialFavoriteEntry>>.Succeeded(entries);
        }

        public static Task<SocialApiResult<SocialNote>> CreateNoteAsync(string token, JObject body, CancellationToken cancellationToken)
        {
            return CreatedNoteAsync("notes/create", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<SocialNote>> EditNoteAsync(string token, JObject body, CancellationToken cancellationToken)
        {
            return CreatedNoteAsync("notes/edit", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> CreateScheduledNoteAsync(string token, JObject body, CancellationToken cancellationToken)
        {
            return ActionAsync("notes/schedule/create", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> DeleteScheduledNoteAsync(string token, string scheduleId, CancellationToken cancellationToken)
        {
            return ActionAsync("notes/schedule/delete", token, NoteBody(scheduleId), cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialScheduledNote>>> GetScheduledNotesAsync(string token,
                                                                                                           CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(AppConstants.SocialScheduledListLimit));

            var response = await PostAsync("notes/schedule/list", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialScheduledNote>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialScheduledNote>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            var notes = await Task.Run(() => SocialScheduledNote.ListFromJson(array), cancellationToken);
            return SocialApiResult<IReadOnlyList<SocialScheduledNote>>.Succeeded(notes);
        }

        public static Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> GetChatHistoryAsync(string token, int limit,
                                                                                               CancellationToken cancellationToken)
        {
            return GetChatHistoryAsync(token, limit, false, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> GetChatHistoryAsync(string token, int limit, bool rooms,
                                                                                                     CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("room", new JValue(rooms));

            return await ChatMessagesFromAsync(await PostAsync("chat/history", token, body, cancellationToken), cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> GetChatRoomTimelineAsync(
            string token, string roomId, string sinceId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(sinceId)) body.Add("sinceId", new JValue(sinceId));
            if (!string.IsNullOrEmpty(untilId)) body.Add("untilId", new JValue(untilId));

            return await ChatMessagesFromAsync(await PostAsync("chat/messages/room-timeline", token, body, cancellationToken), cancellationToken);
        }

        public static async Task<SocialApiResult<SocialChatMessage>> SendChatRoomMessageAsync(string token, string roomId, string text, string fileId,
                                                                                             CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("toRoomId", new JValue(roomId ?? ""));
            if (!string.IsNullOrEmpty(text)) body.Add("text", new JValue(text));
            if (!string.IsNullOrEmpty(fileId)) body.Add("fileId", new JValue(fileId));

            var response = await PostAsync("chat/messages/create-to-room", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialChatMessage>.Failed(response.Status, response.ErrorCode);
            }

            var message = response.Value.Type == JTokenType.Object ? SocialChatMessage.FromJson((JObject)response.Value) : null;
            return message == null
                   ? SocialApiResult<SocialChatMessage>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialChatMessage>.Succeeded(message);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatRoom>>> GetOwnedChatRoomsAsync(string token, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(100));

            var response = await PostAsync("chat/rooms/owned", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<IReadOnlyList<SocialChatRoom>>.Failed(response.Status, response.ErrorCode);
            if (response.Value.Type != JTokenType.Array) return SocialApiResult<IReadOnlyList<SocialChatRoom>>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<IReadOnlyList<SocialChatRoom>>.Succeeded(SocialChatRoom.ListFromJson((JArray)response.Value));
        }

        public static Task<SocialApiResult<IReadOnlyList<SocialChatMembership>>> GetJoinedChatRoomsAsync(string token, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(100));
            return MembershipsFromAsync("chat/rooms/joining", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<IReadOnlyList<SocialChatMembership>>> GetChatRoomMembersAsync(string token, string roomId, string untilId,
                                                                                                      CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("limit", new JValue(100));
            if (!string.IsNullOrEmpty(untilId)) body.Add("untilId", new JValue(untilId));
            return MembershipsFromAsync("chat/rooms/members", token, body, cancellationToken);
        }

        private static async Task<SocialApiResult<IReadOnlyList<SocialChatMembership>>> MembershipsFromAsync(string endpoint, string token, JObject body,
                                                                                                           CancellationToken cancellationToken)
        {
            var response = await PostAsync(endpoint, token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<IReadOnlyList<SocialChatMembership>>.Failed(response.Status, response.ErrorCode);
            if (response.Value.Type != JTokenType.Array) return SocialApiResult<IReadOnlyList<SocialChatMembership>>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<IReadOnlyList<SocialChatMembership>>.Succeeded(SocialChatMembership.ListFromJson((JArray)response.Value));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatInvitation>>> GetChatInvitationsAsync(string token, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(100));

            var response = await PostAsync("chat/rooms/invitations/inbox", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Failed(response.Status, response.ErrorCode);
            if (response.Value.Type != JTokenType.Array) return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Succeeded(SocialChatInvitation.ListFromJson((JArray)response.Value));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatInvitation>>> GetSentChatInvitationsAsync(string token, string roomId,
                                                                                                                  CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("limit", new JValue(100));

            var response = await PostAsync("chat/rooms/invitations/outbox", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Failed(response.Status, response.ErrorCode);
            if (response.Value.Type != JTokenType.Array) return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Failed(SocialApiStatus.Failed);

            return SocialApiResult<IReadOnlyList<SocialChatInvitation>>.Succeeded(SocialChatInvitation.ListFromJson((JArray)response.Value));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> SearchChatMessagesAsync(string token, string query, int limit,
                                                                                                          CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("query", new JValue(query ?? ""));
            body.Add("limit", new JValue(limit));

            return await ChatMessagesFromAsync(await PostAsync("chat/messages/search", token, body, cancellationToken), cancellationToken);
        }

        public static async Task<SocialApiResult<SocialChatRoom>> GetChatRoomAsync(string token, string roomId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            return RoomFrom(await PostAsync("chat/rooms/show", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<SocialChatRoom>> CreateChatRoomAsync(string token, string name, string description,
                                                                                     CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("name", new JValue(name ?? ""));
            if (!string.IsNullOrWhiteSpace(description)) body.Add("description", new JValue(description));
            return RoomFrom(await PostAsync("chat/rooms/create", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<SocialChatRoom>> UpdateChatRoomAsync(string token, string roomId, string name, string description,
                                                                                     CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("name", new JValue(name ?? ""));
            body.Add("description", new JValue(description ?? ""));
            return RoomFrom(await PostAsync("chat/rooms/update", token, body, cancellationToken));
        }

        private static SocialApiResult<SocialChatRoom> RoomFrom(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok) return SocialApiResult<SocialChatRoom>.Failed(response.Status, response.ErrorCode);

            var room = response.Value.Type == JTokenType.Object ? SocialChatRoom.FromJson((JObject)response.Value) : null;
            return room == null ? SocialApiResult<SocialChatRoom>.Failed(SocialApiStatus.Failed) : SocialApiResult<SocialChatRoom>.Succeeded(room);
        }

        public static Task<SocialApiResult<bool>> ChatRoomActionAsync(string endpoint, string token, string roomId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            return ActionAsync(endpoint, token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> MuteChatRoomAsync(string token, string roomId, bool mute, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("mute", new JValue(mute));
            return ActionAsync("chat/rooms/mute", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> InviteToChatRoomAsync(string token, string roomId, string userId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("roomId", new JValue(roomId ?? ""));
            body.Add("userId", new JValue(userId ?? ""));
            return ActionAsync("chat/rooms/invitations/create", token, body, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> GetChatTimelineAsync(
            string token, string userId, string sinceId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("userId", new JValue(userId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(sinceId)) body.Add("sinceId", new JValue(sinceId));
            if (!string.IsNullOrEmpty(untilId)) body.Add("untilId", new JValue(untilId));

            return await ChatMessagesFromAsync(await PostAsync("chat/messages/user-timeline", token, body, cancellationToken), cancellationToken);
        }

        public static async Task<SocialApiResult<SocialChatMessage>> SendChatMessageAsync(string token, string userId, string text, string fileId,
                                                                                         CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("toUserId", new JValue(userId ?? ""));
            if (!string.IsNullOrEmpty(text)) body.Add("text", new JValue(text));
            if (!string.IsNullOrEmpty(fileId)) body.Add("fileId", new JValue(fileId));

            var response = await PostAsync("chat/messages/create-to-user", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialChatMessage>.Failed(response.Status, response.ErrorCode);
            }

            var message = response.Value.Type == JTokenType.Object ? SocialChatMessage.FromJson((JObject)response.Value) : null;
            return message == null
                   ? SocialApiResult<SocialChatMessage>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialChatMessage>.Succeeded(message);
        }

        public static Task<SocialApiResult<bool>> ReactChatMessageAsync(string token, string messageId, string reaction, bool add,
                                                                        CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("messageId", new JValue(messageId ?? ""));
            body.Add("reaction", new JValue(reaction ?? ""));
            return ActionAsync(add ? "chat/messages/react" : "chat/messages/unreact", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> DeleteChatMessageAsync(string token, string messageId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("messageId", new JValue(messageId ?? ""));
            return ActionAsync("chat/messages/delete", token, body, cancellationToken);
        }

        private static async Task<SocialApiResult<IReadOnlyList<SocialChatMessage>>> ChatMessagesFromAsync(SocialApiResult<JToken> response,
                                                                                                         CancellationToken cancellationToken)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialChatMessage>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialChatMessage>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            var messages = await Task.Run(() => SocialChatMessage.ListFromJson(array), cancellationToken);
            return SocialApiResult<IReadOnlyList<SocialChatMessage>>.Succeeded(messages);
        }

        private static async Task<SocialApiResult<SocialNote>> CreatedNoteAsync(string endpoint, string token, JObject body,
                                                                               CancellationToken cancellationToken)
        {
            var response = await PostAsync(endpoint, token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialNote>.Failed(response.Status, response.ErrorCode);
            }

            var root = response.Value.Type == JTokenType.Object ? (JObject)response.Value : null;
            var created = SocialNote.FromJson(SocialJson.Object(root, "createdNote"));
            return created == null
                   ? SocialApiResult<SocialNote>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialNote>.Succeeded(created);
        }

        public static async Task<SocialApiResult<SocialDriveFile>> UploadFileAsync(string token, IRandomAccessStream stream, string fileName,
                                                                                  string contentType, bool isSensitive,
                                                                                  IProgress<HttpProgress> progress,
                                                                                  CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return SocialApiResult<SocialDriveFile>.Failed(SocialApiStatus.TokenRejected);
            }

            Uri uri = new Uri($"https://{MisskeyAuthService.InstanceHost}/api/drive/files/create");
            Func<IHttpContent> content = () =>
            {
                var form = new HttpMultipartFormDataContent();
                form.Add(new HttpStringContent(token), "i");
                form.Add(new HttpStringContent(isSensitive ? "true" : "false"), "isSensitive");
                if (!string.IsNullOrWhiteSpace(fileName)) form.Add(new HttpStringContent(fileName), "name");

                var file = new HttpStreamContent(stream);
                if (!string.IsNullOrWhiteSpace(contentType)) file.Headers.ContentType = new HttpMediaTypeHeaderValue(contentType);
                form.Add(file, "file", string.IsNullOrWhiteSpace(fileName) ? "upload" : fileName);
                return form;
            };

            var response = await SendContentAsync("drive/files/create", uri, content, UploadTimeout, progress, cancellationToken);
            return FileFrom(response);
        }

        public static async Task<SocialApiResult<SocialDriveFile>> UpdateFileAsync(string token, string fileId, string comment, bool isSensitive,
                                                                                  CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("fileId", new JValue(fileId ?? ""));
            body.Add("comment", string.IsNullOrWhiteSpace(comment) ? JValue.CreateNull() : new JValue(comment));
            body.Add("isSensitive", new JValue(isSensitive));

            return FileFrom(await PostAsync("drive/files/update", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialDriveFile>>> GetDriveFilesAsync(
            string token, string folderId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("folderId", string.IsNullOrEmpty(folderId) ? JValue.CreateNull() : new JValue(folderId));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("drive/files", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialDriveFile>>.Failed(response.Status, response.ErrorCode);
            }

            return response.Value.Type == JTokenType.Array
                   ? SocialApiResult<IReadOnlyList<SocialDriveFile>>.Succeeded(SocialDriveFile.ListFromJson((JArray)response.Value))
                   : SocialApiResult<IReadOnlyList<SocialDriveFile>>.Failed(SocialApiStatus.Failed);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialDriveFolder>>> GetDriveFoldersAsync(
            string token, string folderId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("limit", new JValue(limit));
            body.Add("folderId", string.IsNullOrEmpty(folderId) ? JValue.CreateNull() : new JValue(folderId));

            var response = await PostAsync("drive/folders", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialDriveFolder>>.Failed(response.Status, response.ErrorCode);
            }

            return response.Value.Type == JTokenType.Array
                   ? SocialApiResult<IReadOnlyList<SocialDriveFolder>>.Succeeded(SocialDriveFolder.ListFromJson((JArray)response.Value))
                   : SocialApiResult<IReadOnlyList<SocialDriveFolder>>.Failed(SocialApiStatus.Failed);
        }

        private static SocialApiResult<SocialDriveFile> FileFrom(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialDriveFile>.Failed(response.Status, response.ErrorCode);
            }

            var file = response.Value.Type == JTokenType.Object ? SocialDriveFile.FromJson((JObject)response.Value) : null;
            return file == null
                   ? SocialApiResult<SocialDriveFile>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialDriveFile>.Succeeded(file);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialUser>>> SearchUsersAsync(string token, string username, string host, int limit,
                                                                                             CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("username", new JValue(username ?? ""));
            body.Add("host", string.IsNullOrWhiteSpace(host) ? JValue.CreateNull() : new JValue(host));
            body.Add("limit", new JValue(limit));
            body.Add("detail", new JValue(false));

            return UsersFrom(await PostAsync("users/search-by-username-and-host", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialUser>>> SuggestPeopleAsync(string token, string query, int limit,
                                                                                              CancellationToken cancellationToken)
        {
            return UsersFrom(await PostOptionalTokenAsync("users/search", token, PeopleSearchBody(query, false, 0, limit, false), cancellationToken));
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialUserDetail>>> SearchPeopleAsync(string token, string query, bool localOnly,
                                                                                                   int offset, int limit,
                                                                                                   CancellationToken cancellationToken)
        {
            var response = await PostOptionalTokenAsync("users/search", token, PeopleSearchBody(query, localOnly, offset, limit, true),
                                                        cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialUserDetail>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialUserDetail>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            return SocialApiResult<IReadOnlyList<SocialUserDetail>>.Succeeded(await Task.Run(() =>
                (IReadOnlyList<SocialUserDetail>)array.OfType<JObject>()
                                                      .Select(value => SocialUserDetail.FromJson(value))
                                                      .Where(detail => detail != null && detail.User != null)
                                                      .ToList()));
        }

        private static JObject PeopleSearchBody(string query, bool localOnly, int offset, int limit, bool detail)
        {
            JObject body = new JObject();
            body.Add("query", new JValue(query ?? ""));
            body.Add("offset", new JValue(offset));
            body.Add("limit", new JValue(limit));
            body.Add("origin", new JValue(localOnly ? "local" : "combined"));
            body.Add("detail", new JValue(detail));
            return body;
        }

        public static async Task<SocialApiResult<SocialLookupResult>> LookupAsync(string token, string uri, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("uri", new JValue(uri ?? ""));

            var response = await PostAsync("ap/show", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialLookupResult>.Failed(response.Status, response.ErrorCode);
            }

            var found = response.Value.Type == JTokenType.Object ? SocialLookupResult.FromJson((JObject)response.Value) : null;
            return found == null
                   ? SocialApiResult<SocialLookupResult>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialLookupResult>.Succeeded(found);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialUser>>> GetUsersAsync(string token, IReadOnlyList<string> userIds,
                                                                                          CancellationToken cancellationToken)
        {
            var ids = new JArray();
            foreach (var id in userIds.Where(id => !string.IsNullOrEmpty(id)))
            {
                ids.Add(new JValue(id));
            }

            JObject body = new JObject();
            body.Add("userIds", ids);

            return UsersFrom(await PostAsync("users/show", token, body, cancellationToken));
        }

        private static SocialApiResult<IReadOnlyList<SocialUser>> UsersFrom(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialUser>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialUser>>.Failed(SocialApiStatus.Failed);
            }

            var users = new List<SocialUser>();
            foreach (var value in (JArray)response.Value)
            {
                var user = value.Type == JTokenType.Object ? SocialUser.FromJson((JObject)value) : null;
                if (user != null) users.Add(user);
            }

            return SocialApiResult<IReadOnlyList<SocialUser>>.Succeeded(users);
        }

        public static async Task<SocialApiResult<IReadOnlyList<string>>> SearchHashtagsAsync(string token, string query, int limit,
                                                                                            CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("query", new JValue(query ?? ""));
            body.Add("limit", new JValue(limit));

            var response = await PostOptionalTokenAsync("hashtags/search", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<string>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<string>>.Failed(SocialApiStatus.Failed);
            }

            var tags = new List<string>();
            tags.AddRange(((JArray)response.Value).Where(node => node.Type == JTokenType.String && ((string)node).Length > 0)
                                                  .Select(node => (string)node));

            return SocialApiResult<IReadOnlyList<string>>.Succeeded(tags);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialCollection>>> GetCollectionsAsync(
            string token, SocialCollectionKind kind, CancellationToken cancellationToken)
        {
            var endpoint = kind == SocialCollectionKind.List ? "users/lists/list" : "antennas/list";
            var response = await PostAsync(endpoint, token, new JObject(), cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialCollection>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialCollection>>.Failed(SocialApiStatus.Failed);
            }

            return SocialApiResult<IReadOnlyList<SocialCollection>>.Succeeded(SocialCollection.AllFromJson((JArray)response.Value, kind));
        }

        public static async Task<SocialApiResult<SocialCollection>> CreateListAsync(string token, string name,
                                                                                   CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("name", new JValue(name ?? ""));

            return ListFrom(await PostAsync("users/lists/create", token, body, cancellationToken));
        }

        public static async Task<SocialApiResult<SocialCollection>> UpdateListAsync(string token, string listId, string name,
                                                                                   CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("listId", new JValue(listId ?? ""));
            body.Add("name", new JValue(name ?? ""));

            return ListFrom(await PostAsync("users/lists/update", token, body, cancellationToken));
        }

        private static SocialApiResult<SocialCollection> ListFrom(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialCollection>.Failed(response.Status, response.ErrorCode);
            }

            var list = response.Value.Type == JTokenType.Object
                       ? SocialCollection.ListFromJson((JObject)response.Value)
                       : null;

            return list == null
                   ? SocialApiResult<SocialCollection>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialCollection>.Succeeded(list);
        }

        public static Task<SocialApiResult<bool>> DeleteListAsync(string token, string listId, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("listId", new JValue(listId ?? ""));

            return ActionAsync("users/lists/delete", token, body, cancellationToken);
        }

        public static Task<SocialApiResult<bool>> ChangeListMemberAsync(string token, string listId, string userId, bool add,
                                                                       CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("listId", new JValue(listId ?? ""));
            body.Add("userId", new JValue(userId ?? ""));

            return ActionAsync(add ? "users/lists/push" : "users/lists/pull", token, body, cancellationToken);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialFollowEntry>>> GetListMembersAsync(
            string token, string listId, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("listId", new JValue(listId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("users/lists/get-memberships", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Failed(SocialApiStatus.Failed);
            }

            var entries = new List<SocialFollowEntry>();
            foreach (var membership in ((JArray)response.Value).OfType<JObject>())
            {
                var id = SocialJson.String(membership, "id");
                var person = SocialJson.Object(membership, "user");
                var detail = person == null ? null : SocialUserDetail.FromJson(person);
                if (string.IsNullOrEmpty(id) || detail == null) continue;

                entries.Add(new SocialFollowEntry(id, detail));
            }

            return SocialApiResult<IReadOnlyList<SocialFollowEntry>>.Succeeded(entries);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> SearchNotesAsync(
            string token, string query, bool localOnly, string fileType, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("query", new JValue(query ?? ""));
            body.Add("limit", new JValue(limit));
            if (localOnly) body.Add("host", new JValue("."));
            if (!string.IsNullOrEmpty(fileType)) body.Add("filetype", new JValue(fileType));
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            return await NotesFromAsync(await PostOptionalTokenAsync("notes/search", token, body, cancellationToken));
        }

        private static JObject NoteBody(string noteId)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));
            return body;
        }

        private static async Task<SocialApiResult<bool>> ActionAsync(string endpoint, string token, JObject body,
                                                                    CancellationToken cancellationToken)
        {
            var response = await PostAsync(endpoint, token, body, cancellationToken);
            return response.Status == SocialApiStatus.Ok
                   ? SocialApiResult<bool>.Succeeded(true)
                   : SocialApiResult<bool>.Failed(response.Status, response.ErrorCode);
        }

        public static async Task<SocialApiResult<IReadOnlyList<SocialReactionEntry>>> GetReactionsAsync(
            string token, string noteId, string type, string untilId, int limit, CancellationToken cancellationToken)
        {
            JObject body = new JObject();
            body.Add("noteId", new JValue(noteId ?? ""));
            body.Add("limit", new JValue(limit));
            if (!string.IsNullOrEmpty(type))
            {
                body.Add("type", new JValue(type));
            }
            if (!string.IsNullOrEmpty(untilId))
            {
                body.Add("untilId", new JValue(untilId));
            }

            var response = await PostAsync("notes/reactions", token, body, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialReactionEntry>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialReactionEntry>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            return SocialApiResult<IReadOnlyList<SocialReactionEntry>>.Succeeded(
                await Task.Run(() => SocialReactionEntry.ListFromJson(array)));
        }

        public static async Task<SocialApiResult<SocialLinkPreview>> GetUrlPreviewAsync(
            string url, string language, CancellationToken cancellationToken)
        {
            var query = "url=" + Uri.EscapeDataString(url ?? "");
            if (!string.IsNullOrEmpty(language))
            {
                query += "&lang=" + Uri.EscapeDataString(language);
            }

            var response = await SendAsync("url", new Uri($"https://{MisskeyAuthService.InstanceHost}/url?{query}"), null, cancellationToken);
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialLinkPreview>.Failed(response.Status);
            }

            var preview = response.Value.Type == JTokenType.Object
                          ? SocialLinkPreview.FromJson((JObject)response.Value, url)
                          : null;

            return preview == null
                   ? SocialApiResult<SocialLinkPreview>.Failed(SocialApiStatus.Refused)
                   : SocialApiResult<SocialLinkPreview>.Succeeded(preview);
        }

        private static async Task<SocialApiResult<IReadOnlyList<SocialNote>>> NotesFromAsync(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<IReadOnlyList<SocialNote>>.Failed(response.Status, response.ErrorCode);
            }

            if (response.Value.Type != JTokenType.Array)
            {
                return SocialApiResult<IReadOnlyList<SocialNote>>.Failed(SocialApiStatus.Failed);
            }

            var array = (JArray)response.Value;
            return SocialApiResult<IReadOnlyList<SocialNote>>.Succeeded(await Task.Run(() => SocialNote.ListFromJson(array)));
        }

        private static SocialApiResult<SocialUserDetail> UserFrom(SocialApiResult<JToken> response)
        {
            if (response.Status != SocialApiStatus.Ok)
            {
                return SocialApiResult<SocialUserDetail>.Failed(response.Status);
            }

            var detail = response.Value.Type == JTokenType.Object
                         ? SocialUserDetail.FromJson((JObject)response.Value)
                         : null;

            return detail == null
                   ? SocialApiResult<SocialUserDetail>.Failed(SocialApiStatus.Failed)
                   : SocialApiResult<SocialUserDetail>.Succeeded(detail);
        }

        private static Task<SocialApiResult<JToken>> PostAsync(string endpoint, string token, JObject body,
                                                                  CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return Task.FromResult(SocialApiResult<JToken>.Failed(SocialApiStatus.TokenRejected));
            }

            body["i"] = new JValue(token);
            Uri uri = new Uri($"https://{MisskeyAuthService.InstanceHost}/api/{endpoint}");

            return SendAsync(endpoint, uri, JsonText.Write(body), cancellationToken);
        }

        private static Task<SocialApiResult<JToken>> PostOptionalTokenAsync(string endpoint, string token, JObject body,
                                                                               CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(token)) return PostAsync(endpoint, token, body, cancellationToken);

            Uri uri = new Uri($"https://{MisskeyAuthService.InstanceHost}/api/{endpoint}");
            return SendAsync(endpoint, uri, JsonText.Write(body), cancellationToken);
        }

        private static Task<SocialApiResult<JToken>> SendAsync(string endpoint, Uri uri, string jsonBody,
                                                                  CancellationToken cancellationToken)
        {
            Func<IHttpContent> content = null;
            if (jsonBody != null)
            {
                content = () => new HttpStringContent(jsonBody, Windows.Storage.Streams.UnicodeEncoding.Utf8, "application/json");
            }

            return SendContentAsync(endpoint, uri, content, RequestTimeout, null, cancellationToken);
        }

        private static async Task<SocialApiResult<JToken>> SendContentAsync(string endpoint, Uri uri, Func<IHttpContent> contentFactory,
                                                                               TimeSpan deadline, IProgress<HttpProgress> progress,
                                                                               CancellationToken cancellationToken)
        {
            if (IsHeldOff(endpoint))
            {
                AppLog.Warning($"SocialApiService: {endpoint} not sent; fort.social asked to wait");
                return SocialApiResult<JToken>.Failed(SocialApiStatus.RateLimited, RateLimitCode);
            }

            using (var timeout = new CancellationTokenSource(deadline))
            {
                try
                {
                    using (var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken))
                    using (var content = contentFactory == null ? null : contentFactory())
                    using (var response = content == null
                                          ? await s_client.Value.GetAsync(uri).AsTask(linked.Token)
                                          : progress == null
                                            ? await s_client.Value.PostAsync(uri, content).AsTask(linked.Token)
                                            : await s_client.Value.PostAsync(uri, content).AsTask(linked.Token, progress))
                    {
                        var text = await response.Content.ReadAsStringAsync().AsTask(linked.Token);

                        if (!response.IsSuccessStatusCode)
                        {
                            string serverDetail;
                            var errorCode = ReadErrorCode(text, out serverDetail);
                            var status = ClassifyFailure((int)response.StatusCode, errorCode);
                            if (status == SocialApiStatus.RateLimited) HoldOff(endpoint, RetryDelay(response));

                            AppLog.Warning(serverDetail == null
                                           ? $"SocialApiService: {endpoint} answered {(int)response.StatusCode} {errorCode} ({status})"
                                           : $"SocialApiService: {endpoint} answered {(int)response.StatusCode} {errorCode} ({status}): {serverDetail}");
                            return SocialApiResult<JToken>.Failed(status, errorCode);
                        }

                        if (string.IsNullOrWhiteSpace(text))
                        {
                            return SocialApiResult<JToken>.Succeeded(JValue.CreateNull());
                        }

                        var parsed = await Task.Run(() =>
                        {
                            JToken value;
                            return JsonText.TryParse(text, out value) ? value : null;
                        });
                        if (parsed == null)
                        {
                            AppLog.Warning($"SocialApiService: {endpoint} returned something that is not JSON");
                            return SocialApiResult<JToken>.Failed(SocialApiStatus.Failed);
                        }

                        return SocialApiResult<JToken>.Succeeded(parsed);
                    }
                }
                catch (Exception ex)
                {
                    if (cancellationToken.IsCancellationRequested) throw;

                    var status = timeout.IsCancellationRequested || WebError.GetStatus(ex.HResult) != WebErrorStatus.Unknown
                                 ? SocialApiStatus.Unreachable
                                 : SocialApiStatus.Failed;
                    AppLog.Error($"SocialApiService: {endpoint} failed ({status})", ex);
                    return SocialApiResult<JToken>.Failed(status);
                }
            }
        }

        private static bool IsHeldOff(string endpoint)
        {
            lock (s_holdOffGate)
            {
                DateTime until;
                if (!s_heldOffUntil.TryGetValue(endpoint, out until)) return false;
                if (DateTime.UtcNow < until) return true;

                s_heldOffUntil.Remove(endpoint);
                return false;
            }
        }

        private static void HoldOff(string endpoint, TimeSpan delay)
        {
            lock (s_holdOffGate)
            {
                s_heldOffUntil[endpoint] = DateTime.UtcNow + delay;
            }
        }

        private static TimeSpan RetryDelay(HttpResponseMessage response)
        {
            TimeSpan? delay = null;
            try
            {
                var retryAfter = response.Headers.RetryAfter;
                if (retryAfter != null && retryAfter.Delta.HasValue)
                {
                    delay = retryAfter.Delta.Value;
                }
                else if (retryAfter != null && retryAfter.Date.HasValue)
                {
                    delay = retryAfter.Date.Value - DateTimeOffset.UtcNow;
                }

                if (delay == null)
                {
                    var clear = response.Headers.FirstOrDefault(header => string.Equals(header.Key, RateLimitClearHeader,
                                                                                        StringComparison.OrdinalIgnoreCase)).Value;
                    double seconds;
                    if (clear != null && double.TryParse(clear, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                    {
                        delay = TimeSpan.FromSeconds(seconds);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialApiService: could not read the rate limit headers", ex);
            }

            if (delay == null) return DefaultHoldOff;
            if (delay.Value < MinimumHoldOff) return MinimumHoldOff;
            return delay.Value > MaximumHoldOff ? MaximumHoldOff : delay.Value;
        }

        private static string ReadErrorCode(string body, out string serverDetail)
        {
            serverDetail = null;
            JObject parsed;
            if (string.IsNullOrEmpty(body) || !JsonText.TryParseObject(body, out parsed)) return null;

            var error = SocialJson.Object(parsed, "error");
            var inner = SocialJson.Object(SocialJson.Object(error, "info"), "e");
            var message = SocialJson.String(inner, "message");
            if (!string.IsNullOrEmpty(message))
            {
                if (message.Length > ServerDetailMaxLength) message = message.Substring(0, ServerDetailMaxLength);
                serverDetail = $"{SocialJson.String(inner, "code")} \"{message}\" (error id {SocialJson.String(inner, "id")})";
            }

            return SocialJson.String(error, "code");
        }

        private static SocialApiStatus ClassifyFailure(int statusCode, string errorCode)
        {
            if (statusCode == 401) return SocialApiStatus.TokenRejected;
            if (statusCode == 429) return SocialApiStatus.RateLimited;
            if (statusCode == 400 || statusCode == 404 || statusCode == 422) return SocialApiStatus.Refused;
            if (statusCode != 403) return SocialApiStatus.Failed;

            return string.Equals(errorCode, PermissionDeniedCode, StringComparison.Ordinal)
                   ? SocialApiStatus.PermissionDenied
                   : SocialApiStatus.Failed;
        }
    }
}
