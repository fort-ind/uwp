using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialUserField
    {
        public SocialUserField(string name, string value)
            : this(name, value, false)
        {
        }

        public SocialUserField(string name, string value, bool isVerified)
        {
            Name = name;
            Value = value;
            IsVerified = isVerified;
        }

        public string Name { get; private set; }

        public string Value { get; private set; }

        public bool IsVerified { get; private set; }
    }

    public sealed class SocialRole
    {
        public SocialRole(string name, string color, string iconUrl, string description)
        {
            Name = name;
            Color = color;
            IconUrl = iconUrl;
            Description = description;
        }

        public string Name { get; private set; }

        public string Color { get; private set; }

        public string IconUrl { get; private set; }

        public string Description { get; private set; }
    }

    public sealed class SocialUserDetail
    {
        private const string PublicVisibility = "public";

        private const string FollowersOnlyVisibility = "followers";

        private static readonly string[] CachedKeys =
        {
            "id", "username", "host", "name", "avatarUrl", "avatarBlurhash", "isBot", "emojis",
            "description", "location", "birthday", "createdAt", "bannerUrl", "bannerBlurhash", "fields",
            "notesCount", "followingCount", "followersCount", "followingVisibility", "followersVisibility",
            "isLocked", "roles", "isCat", "speakAsCat", "autoAcceptFollowed", "publicReactions",
            "hideOnlineStatus", "isExplorable", "noCrawle", "preventAiLearning", "chatScope",
            "mutedWords", "hardMutedWords", "mutedInstances", "notificationRecieveConfig", "defaultCW",
            "defaultSensitive", "alwaysMarkNsfw", "autoSensitive", "lang", "followedMessage",
            "requireSigninToViewContents", "enableRss", "noindex", "carefulBot",
            "makeNotesFollowersOnlyBefore", "makeNotesHiddenBefore", "policies", "rejectQuotes"
        };

        private SocialUserDetail()
        {
        }

        public SocialUser User { get; private set; }

        public string Description { get; private set; }

        public string Location { get; private set; }

        public string Birthday { get; private set; }

        public DateTimeOffset CreatedAt { get; private set; }

        public string BannerUrl { get; private set; }

        public string BannerBlurhash { get; private set; }

        public IReadOnlyList<SocialUserField> Fields { get; private set; }

        public int? NotesCount { get; private set; }

        public int? FollowingCount { get; private set; }

        public int? FollowersCount { get; private set; }

        public string FollowingVisibility { get; private set; }

        public string FollowersVisibility { get; private set; }

        public bool IsFollowing { get; private set; }

        public bool IsFollowed { get; private set; }

        public bool HasPendingFollowRequest { get; private set; }

        public bool IsLocked { get; private set; }

        public bool IsSuspended { get; private set; }

        public bool HasMoved { get; private set; }

        public bool IsCat { get; private set; }

        public bool SpeaksAsCat { get; private set; }

        public IReadOnlyList<SocialNote> PinnedNotes { get; private set; }

        public IReadOnlyList<SocialRole> Roles { get; private set; }

        public bool? CanChat { get; private set; }

        public string ChatScope { get; private set; }

        public string Memo { get; private set; }

        public bool PublicReactions { get; private set; }

        public bool NotifiesOnPosts { get; private set; }

        public bool ShowsReplies { get; private set; }

        internal SocialUserDetail WithFollowOptions(bool notifiesOnPosts, bool showsReplies)
        {
            var copy = (SocialUserDetail)MemberwiseClone();
            copy.NotifiesOnPosts = notifiesOnPosts;
            copy.ShowsReplies = showsReplies;
            return copy;
        }

        internal SocialUserDetail WithMemo(string memo)
        {
            var copy = (SocialUserDetail)MemberwiseClone();
            copy.Memo = memo;
            return copy;
        }

        internal SocialUserDetail AsPendingRequest()
        {
            var copy = (SocialUserDetail)MemberwiseClone();
            copy.HasPendingFollowRequest = true;
            return copy;
        }

        internal SocialUserDetail WithoutFollower()
        {
            var copy = (SocialUserDetail)MemberwiseClone();
            copy.IsFollowed = false;
            return copy;
        }

        public bool ChatRefused
        {
            get { return CanChat.HasValue && !CanChat.GetValueOrDefault(); }
        }

        public bool ShowsFollowingCount(string viewerId)
        {
            return FollowingCount.HasValue && IsVisibleTo(FollowingVisibility, viewerId);
        }

        public bool ShowsFollowersCount(string viewerId)
        {
            return FollowersCount.HasValue && IsVisibleTo(FollowersVisibility, viewerId);
        }

        private bool IsVisibleTo(string visibility, string viewerId)
        {
            if (!string.IsNullOrEmpty(viewerId) && string.Equals(viewerId, User.Id, StringComparison.Ordinal)) return true;
            if (string.IsNullOrEmpty(visibility)) return true;
            if (string.Equals(visibility, PublicVisibility, StringComparison.Ordinal)) return true;
            if (string.Equals(visibility, FollowersOnlyVisibility, StringComparison.Ordinal)) return IsFollowing;
            return false;
        }

        internal static SocialUserDetail FromJson(JObject obj)
        {
            var user = SocialUser.FromJson(obj);
            if (user == null || string.IsNullOrWhiteSpace(user.Id)) return null;

            return new SocialUserDetail
            {
                User = user,
                Description = SocialJson.String(obj, "description"),
                Location = SocialJson.String(obj, "location"),
                Birthday = SocialJson.String(obj, "birthday"),
                CreatedAt = SocialJson.Date(obj, "createdAt"),
                BannerUrl = SocialJson.String(obj, "bannerUrl"),
                BannerBlurhash = SocialJson.String(obj, "bannerBlurhash"),
                Fields = FieldsFromJson(SocialJson.Array(obj, "fields"), SocialJson.StringList(obj, "verifiedLinks")),
                NotesCount = SocialJson.Int(obj, "notesCount"),
                FollowingCount = SocialJson.Int(obj, "followingCount"),
                FollowersCount = SocialJson.Int(obj, "followersCount"),
                FollowingVisibility = SocialJson.String(obj, "followingVisibility"),
                FollowersVisibility = SocialJson.String(obj, "followersVisibility"),
                IsFollowing = SocialJson.Bool(obj, "isFollowing").GetValueOrDefault(),
                IsFollowed = SocialJson.Bool(obj, "isFollowed").GetValueOrDefault(),
                HasPendingFollowRequest = SocialJson.Bool(obj, "hasPendingFollowRequestFromYou").GetValueOrDefault(),
                IsLocked = SocialJson.Bool(obj, "isLocked").GetValueOrDefault(),
                IsSuspended = SocialJson.Bool(obj, "isSuspended").GetValueOrDefault(),
                HasMoved = !string.IsNullOrWhiteSpace(SocialJson.String(obj, "movedTo")),
                IsCat = SocialJson.Bool(obj, "isCat").GetValueOrDefault(),
                SpeaksAsCat = SocialJson.Bool(obj, "speakAsCat").GetValueOrDefault(),
                PinnedNotes = SocialNote.ListFromJson(SocialJson.Array(obj, "pinnedNotes")),
                Roles = RolesFromJson(SocialJson.Array(obj, "roles")),
                CanChat = SocialJson.Bool(obj, "canChat"),
                ChatScope = SocialJson.String(obj, "chatScope"),
                Memo = SocialJson.String(obj, "memo"),
                PublicReactions = SocialJson.Bool(obj, "publicReactions").GetValueOrDefault(),
                NotifiesOnPosts = string.Equals(SocialJson.String(obj, "notify"), "normal", StringComparison.Ordinal),
                ShowsReplies = SocialJson.Bool(obj, "withReplies").GetValueOrDefault()
            };
        }

        internal static string ToCacheJson(JObject obj)
        {
            if (obj == null) return null;

            var subset = new JObject();
            foreach (var key in CachedKeys)
            {
                JToken value;
                if (obj.TryGetValue(key, out value) && value != null && value.Type != JTokenType.Null)
                {
                    subset[key] = value.DeepClone();
                }
            }

            return JsonText.Write(subset);
        }

        public static SocialUserDetail FromProfile(UserProfile profile)
        {
            if (profile == null || string.IsNullOrWhiteSpace(profile.UserId)) return null;

            JObject cached;
            if (!string.IsNullOrEmpty(profile.DetailJson) && JsonText.TryParseObject(profile.DetailJson, out cached))
            {
                var detail = FromJson(cached);
                if (detail != null && string.Equals(detail.User.Id, profile.UserId, StringComparison.Ordinal)) return detail;
            }

            var obj = new JObject();
            PutString(obj, "id", profile.UserId);
            PutString(obj, "username", profile.Username);
            PutString(obj, "host", profile.Host);
            PutString(obj, "name", profile.DisplayName);
            PutString(obj, "avatarUrl", profile.AvatarUrl);
            PutString(obj, "description", profile.Bio);
            PutString(obj, "bannerUrl", profile.BannerUrl);
            PutString(obj, "bannerBlurhash", profile.BannerBlurhash);

            if (profile.FollowingCount.HasValue) obj["followingCount"] = new JValue(profile.FollowingCount.Value);
            if (profile.FollowersCount.HasValue) obj["followersCount"] = new JValue(profile.FollowersCount.Value);

            if (profile.CreatedDate > DateTime.MinValue)
            {
                PutString(obj, "createdAt", profile.CreatedDate.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
            }

            return FromJson(obj);
        }

        private static void PutString(JObject obj, string key, string value)
        {
            if (!string.IsNullOrEmpty(value)) obj[key] = new JValue(value);
        }

        private static IReadOnlyList<SocialRole> RolesFromJson(JArray array)
        {
            var roles = new List<SocialRole>();
            if (array == null) return roles;

            foreach (var role in array.OfType<JObject>())
            {
                var name = SocialJson.String(role, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;

                roles.Add(new SocialRole(name.Trim(),
                                         SocialJson.String(role, "color"),
                                         SocialJson.String(role, "iconUrl"),
                                         SocialJson.String(role, "description")));
            }

            return roles;
        }

        private static IReadOnlyList<SocialUserField> FieldsFromJson(JArray array, IReadOnlyList<string> verifiedLinks)
        {
            var fields = new List<SocialUserField>();
            if (array == null) return fields;

            var verified = new HashSet<string>(verifiedLinks ?? new string[0], StringComparer.Ordinal);

            foreach (var field in array.OfType<JObject>())
            {
                var name = SocialJson.String(field, "name");
                var text = SocialJson.String(field, "value");
                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(text)) continue;

                fields.Add(new SocialUserField(name ?? "", text ?? "", text != null && (verified.Contains(text) || verified.Contains(text.Trim()))));
            }

            return fields;
        }
    }
}
