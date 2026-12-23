using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialUser
    {
        private SocialUser()
        {
        }

        public string Id { get; private set; }

        public string Username { get; private set; }

        public string Host { get; private set; }

        public string Name { get; private set; }

        public string AvatarUrl { get; private set; }

        public string AvatarBlurhash { get; private set; }

        public bool IsBot { get; private set; }

        public string MandatoryContentWarning { get; private set; }

        public SocialInstance Instance { get; private set; }

        public SocialOnlineStatus OnlineStatus { get; private set; }

        public IReadOnlyDictionary<string, string> Emojis { get; private set; }

        public string DisplayName
        {
            get { return MfmText.IsBlankName(Name) ? Username : MfmText.CleanName(Name); }
        }

        public string Handle
        {
            get
            {
                return string.IsNullOrWhiteSpace(Host)
                       ? "@" + Username
                       : "@" + Username + "@" + Host;
            }
        }

        internal static SocialUser FromJson(JObject obj)
        {
            if (obj == null) return null;

            var username = SocialJson.String(obj, "username");
            if (string.IsNullOrWhiteSpace(username)) return null;

            return new SocialUser
            {
                Id = SocialJson.String(obj, "id"),
                Username = username,
                Host = SocialJson.String(obj, "host"),
                Name = SocialJson.String(obj, "name"),
                AvatarUrl = SocialJson.String(obj, "avatarUrl"),
                AvatarBlurhash = SocialJson.String(obj, "avatarBlurhash"),
                IsBot = SocialJson.Bool(obj, "isBot").GetValueOrDefault(),
                MandatoryContentWarning = SocialJson.String(obj, "mandatoryCW"),
                Instance = SocialInstance.FromJson(SocialJson.Object(obj, "instance")),
                OnlineStatus = OnlineStatusOf(SocialJson.String(obj, "onlineStatus")),
                Emojis = SocialJson.StringMap(obj, "emojis")
            };
        }

        private static SocialOnlineStatus OnlineStatusOf(string value)
        {
            switch (value)
            {
                case "online": return SocialOnlineStatus.Online;
                case "active": return SocialOnlineStatus.Active;
                case "offline": return SocialOnlineStatus.Offline;
                default: return SocialOnlineStatus.Unknown;
            }
        }

        internal JObject ToJson()
        {
            var obj = new JObject();
            SocialJson.Put(obj, "id", Id);
            SocialJson.Put(obj, "username", Username);
            SocialJson.Put(obj, "host", Host);
            SocialJson.Put(obj, "name", Name);
            SocialJson.Put(obj, "avatarUrl", AvatarUrl);
            SocialJson.Put(obj, "avatarBlurhash", AvatarBlurhash);
            obj.Add("isBot", new JValue(IsBot));
            SocialJson.Put(obj, "mandatoryCW", MandatoryContentWarning);
            if (Instance != null) obj.Add("instance", Instance.ToJson());

            var emojis = new JObject();
            foreach (var pair in Emojis)
            {
                emojis.Add(pair.Key, new JValue(pair.Value ?? ""));
            }
            obj.Add("emojis", emojis);
            return obj;
        }
    }

    public sealed class SocialNote
    {
        private const string DirectVisibility = "specified";

        private const int DefaultDepth = 2;

        private SocialNote()
        {
        }

        public string Id { get; private set; }

        public DateTimeOffset CreatedAt { get; private set; }

        public string Text { get; private set; }

        public string ContentWarning { get; private set; }

        public string DisplayContentWarning { get; private set; }

        public string Visibility { get; private set; }

        public bool IsDirect
        {
            get { return string.Equals(Visibility, DirectVisibility, StringComparison.Ordinal); }
        }

        public SocialUser User { get; private set; }

        public string RenoteId { get; private set; }

        public SocialNote Renote { get; private set; }

        public string ReplyId { get; private set; }

        public SocialNote Reply { get; private set; }

        public bool IsHidden { get; private set; }

        public IReadOnlyList<SocialDriveFile> Files { get; private set; }

        public bool HasPoll { get; private set; }

        public IReadOnlyDictionary<string, string> Emojis { get; private set; }

        public IReadOnlyDictionary<string, string> MentionHandles { get; private set; }

        public int RepliesCount { get; private set; }

        public int RenoteCount { get; private set; }

        public int ReactionCount { get; private set; }

        public string UserId { get; private set; }

        public DateTimeOffset? UpdatedAt { get; private set; }

        public bool LocalOnly { get; private set; }

        public string ReactionAcceptance { get; private set; }

        public IReadOnlyList<SocialReactionCount> Reactions { get; private set; }

        public IReadOnlyDictionary<string, string> ReactionEmojis { get; private set; }

        public string MyReaction { get; private set; }

        public SocialPoll Poll { get; private set; }

        public IReadOnlyList<string> VisibleUserIds { get; private set; }

        public IReadOnlyList<string> MentionIds { get; private set; }

        public IReadOnlyList<string> FileIds { get; private set; }

        public string RemoteUri { get; private set; }

        public string RemoteUrl { get; private set; }

        public bool IsPureRenote
        {
            get
            {
                return Renote != null
                       && string.IsNullOrEmpty(Text)
                       && string.IsNullOrEmpty(ContentWarning)
                       && Files.Count == 0
                       && !HasPoll;
            }
        }

        internal static SocialNote FromJson(JObject obj)
        {
            return FromJson(obj, DefaultDepth);
        }

        private static SocialNote FromJson(JObject obj, int depth)
        {
            if (obj == null) return null;

            var id = SocialJson.String(obj, "id");
            if (string.IsNullOrWhiteSpace(id)) return null;

            var isHidden = SocialJson.Bool(obj, "isHidden").GetValueOrDefault();
            var reactions = isHidden
                            ? (IReadOnlyList<SocialReactionCount>)new SocialReactionCount[0]
                            : SocialReactionCount.ListFromJson(SocialJson.Object(obj, "reactions"));
            var updatedAt = SocialJson.Date(obj, "updatedAt");
            var poll = SocialPoll.FromJson(SocialJson.Object(obj, "poll"));
            var myReaction = SocialJson.String(obj, "myReaction");
            var contentWarning = SocialJson.String(obj, "cw");
            var user = SocialUser.FromJson(SocialJson.Object(obj, "user"));

            return new SocialNote
            {
                Id = id,
                UserId = SocialJson.String(obj, "userId"),
                UpdatedAt = updatedAt == DateTimeOffset.MinValue ? (DateTimeOffset?)null : updatedAt,
                LocalOnly = SocialJson.Bool(obj, "localOnly").GetValueOrDefault(),
                ReactionAcceptance = SocialJson.String(obj, "reactionAcceptance"),
                Reactions = reactions,
                ReactionEmojis = SocialJson.StringMap(obj, "reactionEmojis"),
                MyReaction = string.IsNullOrEmpty(myReaction) ? null : SocialReactions.Normalize(myReaction),
                Poll = poll,
                VisibleUserIds = SocialJson.StringList(obj, "visibleUserIds"),
                MentionIds = SocialJson.StringList(obj, "mentions"),
                FileIds = SocialJson.StringList(obj, "fileIds"),
                RemoteUri = SocialJson.String(obj, "uri"),
                RemoteUrl = SocialJson.String(obj, "url"),
                CreatedAt = SocialJson.Date(obj, "createdAt"),
                Text = SocialJson.String(obj, "text"),
                ContentWarning = contentWarning,
                DisplayContentWarning = MergeContentWarning(contentWarning, user == null ? null : user.MandatoryContentWarning),
                Visibility = SocialJson.String(obj, "visibility"),
                User = user,
                RenoteId = SocialJson.String(obj, "renoteId"),
                Renote = depth > 0 ? FromJson(SocialJson.Object(obj, "renote"), depth - 1) : null,
                ReplyId = SocialJson.String(obj, "replyId"),
                Reply = depth > 0 ? FromJson(SocialJson.Object(obj, "reply"), 0) : null,
                IsHidden = isHidden,
                Files = SocialDriveFile.ListFromJson(SocialJson.Array(obj, "files")),
                HasPoll = poll != null,
                Emojis = SocialJson.StringMap(obj, "emojis"),
                MentionHandles = SocialJson.StringMap(obj, "mentionHandles"),
                RepliesCount = SocialJson.Int(obj, "repliesCount") ?? 0,
                RenoteCount = SocialJson.Int(obj, "renoteCount") ?? 0,
                ReactionCount = SocialJson.Int(obj, "reactionCount") ?? SocialReactionCount.Total(reactions)
            };
        }

        internal static string MergeContentWarning(string original, string additional)
        {
            if (string.IsNullOrEmpty(original)) return string.IsNullOrEmpty(additional) ? original : additional;
            if (string.IsNullOrEmpty(additional)) return original;

            return ContainsWholePhrase(original, additional) ? original : original + ", " + additional;
        }

        private static bool ContainsWholePhrase(string input, string phrase)
        {
            var start = 0;
            while (start <= input.Length - phrase.Length)
            {
                var index = input.IndexOf(phrase, start, StringComparison.Ordinal);
                if (index < 0) return false;

                var end = index + phrase.Length;
                if ((index == 0 || !IsAsciiWordChar(input[index - 1])) && (end == input.Length || !IsAsciiWordChar(input[end])))
                {
                    return true;
                }

                start = index + 1;
            }

            return false;
        }

        private static bool IsAsciiWordChar(char ch)
        {
            return (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_';
        }

        public static SocialNote FromJsonValue(JToken value)
        {
            return value != null && value.Type == JTokenType.Object ? FromJson((JObject)value) : null;
        }

        public static IReadOnlyList<SocialNote> ListFromJson(JArray array)
        {
            var notes = new List<SocialNote>();
            if (array == null) return notes;

            notes.AddRange(array.OfType<JObject>().Select(value => FromJson(value)).Where(note => note != null));

            return notes;
        }
    }

    public sealed class SocialNotification
    {
        private SocialNotification()
        {
        }

        public string Id { get; private set; }

        public string Type { get; private set; }

        public DateTimeOffset CreatedAt { get; private set; }

        public SocialUser User { get; private set; }

        public SocialNote Note { get; private set; }

        public string Reaction { get; private set; }

        public string RoleName { get; private set; }

        public string AppHeader { get; private set; }

        public string AppBody { get; private set; }

        public string RoomName { get; private set; }

        public string Achievement { get; private set; }

        public static SocialNotification FromJson(JObject obj)
        {
            if (obj == null) return null;

            var id = SocialJson.String(obj, "id");
            var type = SocialJson.String(obj, "type");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(type)) return null;

            var role = SocialJson.Object(obj, "role");
            var invitedRoom = SocialJson.Object(SocialJson.Object(obj, "invitation"), "room");

            return new SocialNotification
            {
                RoomName = invitedRoom == null ? null : SocialJson.String(invitedRoom, "name"),
                Id = id,
                Type = type,
                CreatedAt = SocialJson.Date(obj, "createdAt"),
                User = SocialUser.FromJson(SocialJson.Object(obj, "user")),
                Note = SocialNote.FromJson(SocialJson.Object(obj, "note")),
                Reaction = SocialJson.String(obj, "reaction"),
                RoleName = role == null ? null : SocialJson.String(role, "name"),
                AppHeader = SocialJson.String(obj, "header"),
                AppBody = SocialJson.String(obj, "body"),
                Achievement = SocialJson.String(obj, "achievement")
            };
        }

        public static IReadOnlyList<SocialNotification> ListFromJson(JArray array)
        {
            var notifications = new List<SocialNotification>();
            if (array == null) return notifications;

            notifications.AddRange(array.OfType<JObject>().Select(value => FromJson(value)).Where(notification => notification != null));

            return notifications;
        }
    }

    internal static class SocialJson
    {
        private static readonly IReadOnlyDictionary<string, string> s_emptyMap =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly IReadOnlyList<string> s_emptyList = new string[0];

        public static IReadOnlyDictionary<string, string> EmptyMap
        {
            get { return s_emptyMap; }
        }

        public static void Put(JObject obj, string key, string value)
        {
            obj[key] = value == null ? JValue.CreateNull() : new JValue(value);
        }

        public static string String(JObject obj, string key)
        {
            var value = Token(obj, key);
            return value != null && value.Type == JTokenType.String ? (string)value : null;
        }

        public static JObject Object(JObject obj, string key)
        {
            var value = Token(obj, key);
            return value != null && value.Type == JTokenType.Object ? (JObject)value : null;
        }

        public static JArray Array(JObject obj, string key)
        {
            var value = Token(obj, key);
            return value != null && value.Type == JTokenType.Array ? (JArray)value : null;
        }

        public static int? Int(JObject obj, string key)
        {
            var value = Token(obj, key);
            if (!JsonText.IsNumber(value)) return null;

            var number = (double)value;
            if (double.IsNaN(number)) return null;
            if (number >= int.MaxValue) return int.MaxValue;
            if (number <= int.MinValue) return int.MinValue;
            return (int)number;
        }

        public static double? Double(JObject obj, string key)
        {
            var value = Token(obj, key);
            if (!JsonText.IsNumber(value)) return null;

            var number = (double)value;
            return double.IsNaN(number) || double.IsInfinity(number) ? (double?)null : number;
        }

        public static bool? Bool(JObject obj, string key)
        {
            var value = Token(obj, key);
            return value != null && value.Type == JTokenType.Boolean ? (bool)value : (bool?)null;
        }

        public static IReadOnlyList<string> EmptyList
        {
            get { return s_emptyList; }
        }

        public static IReadOnlyList<string> StringList(JObject obj, string key)
        {
            var array = Array(obj, key);
            if (array == null || array.Count == 0) return s_emptyList;

            var result = new List<string>(array.Count);
            result.AddRange(array.Where(token => token.Type == JTokenType.String).Select(token => (string)token).Where(text => !string.IsNullOrEmpty(text)));

            return result.Count == 0 ? s_emptyList : result;
        }

        public static IReadOnlyDictionary<string, string> StringMap(JObject obj, string key)
        {
            var map = Object(obj, key);
            if (map == null || map.Count == 0) return s_emptyMap;

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in map.Properties().Where(entry => entry.Value.Type == JTokenType.String))
            {
                var text = (string)property.Value;
                if (!string.IsNullOrEmpty(property.Name) && !string.IsNullOrEmpty(text))
                {
                    result[property.Name] = text;
                }
            }

            return result.Count == 0 ? s_emptyMap : result;
        }

        public static DateTimeOffset Date(JObject obj, string key)
        {
            DateTimeOffset parsed;
            var raw = String(obj, key);
            if (!string.IsNullOrEmpty(raw) &&
                DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out parsed))
            {
                return parsed;
            }

            return DateTimeOffset.MinValue;
        }

        private static JToken Token(JObject obj, string key)
        {
            JToken value;
            return obj != null && obj.TryGetValue(key, out value) ? value : null;
        }
    }
}
