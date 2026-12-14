using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class SocialFeedItem : BindableBase, ISocialFeedEntry
    {
        private const int ExcerptTextElements = 280;

        private const int AvatarDecodeSize = 40;

        private const int GroupReactionLimit = 8;

        private static readonly IReadOnlyList<SocialUser> s_noPeople = new SocialUser[0];

        private static readonly IReadOnlyList<SocialFeedReaction> s_noReactions = new SocialFeedReaction[0];

        private bool _isGroup;

        private bool _isUnread;

        private ImageSource _avatar;

        private bool _avatarCreated;

        private string _timeText;

        private SocialFollowRequestState _requestState;

        private bool _requestBusy;

        private SocialFeedItem()
        {
        }

        public string Id { get; private set; }

        public string PagingId
        {
            get { return Id; }
        }

        public string Glyph { get; private set; }

        public string Title { get; private set; }

        public string Body { get; private set; }

        public bool IsDirect { get; private set; }

        public DateTimeOffset CreatedAt { get; private set; }

        public string TimeText
        {
            get { return _timeText; }
        }

        public string TimeFull { get; private set; }

        public string ActorName { get; private set; }

        public SocialUser Actor { get; private set; }

        public string ActorProfileLabel
        {
            get { return Actor == null ? "" : LocalizedStrings.Format("SocialMenuViewUserFormat", Actor.Handle); }
        }

        public bool HasActorProfile
        {
            get { return Actor != null && !string.IsNullOrEmpty(Actor.Id); }
        }

        public Uri AvatarUri { get; private set; }

        public string TargetUrl { get; private set; }

        public SocialNote ThreadNote { get; private set; }

        public bool OpensActor { get; private set; }

        public bool OpensChatInvitations { get; private set; }

        public bool IsFollowRequest { get; private set; }

        public string GroupKey { get; private set; }

        public IReadOnlyList<SocialNotification> Members { get; private set; }

        public IReadOnlyList<SocialUser> GroupPeople { get; private set; } = s_noPeople;

        public IReadOnlyList<SocialFeedReaction> GroupReactions { get; private set; } = s_noReactions;

        public Visibility GroupVisibility
        {
            get { return _isGroup && GroupPeople.Count > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility GroupReactionsVisibility
        {
            get { return _isGroup && GroupReactions.Count > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        public SocialFollowRequestState RequestState
        {
            get { return _requestState; }
            set
            {
                if (!SetProperty(ref _requestState, value)) return;
                OnPropertyChanged("RequestActionsVisibility");
                OnPropertyChanged("RequestOutcome");
                OnPropertyChanged("RequestOutcomeVisibility");
            }
        }

        public bool RequestBusy
        {
            get { return _requestBusy; }
            set
            {
                if (SetProperty(ref _requestBusy, value)) OnPropertyChanged("RequestIdle");
            }
        }

        public bool RequestIdle
        {
            get { return !_requestBusy; }
        }

        public Visibility RequestActionsVisibility
        {
            get { return IsFollowRequest && _requestState == SocialFollowRequestState.Pending ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string RequestOutcome
        {
            get { return SocialFollowRequestService.OutcomeText(_requestState); }
        }

        public Visibility RequestOutcomeVisibility
        {
            get { return IsFollowRequest && !string.IsNullOrEmpty(RequestOutcome) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string AcceptRequestLabel
        {
            get { return LocalizedStrings.Format("SocialFollowRequestAcceptNameFormat", ActorName ?? ""); }
        }

        public string RejectRequestLabel
        {
            get { return LocalizedStrings.Format("SocialFollowRequestRejectNameFormat", ActorName ?? ""); }
        }

        public Visibility BodyVisibility
        {
            get { return string.IsNullOrEmpty(Body) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility ActorVisibility
        {
            get { return string.IsNullOrEmpty(ActorName) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility GlyphPlateVisibility
        {
            get { return !_isGroup && string.IsNullOrEmpty(ActorName) ? Visibility.Visible : Visibility.Collapsed; }
        }

        public ImageSource Avatar
        {
            get
            {
                if (_avatarCreated) return _avatar;
                _avatarCreated = true;

                if (AvatarUri == null) return null;

                _avatar = RemoteImage.Load(AvatarUri, AvatarDecodeSize, AvatarDecodeSize);
                return _avatar;
            }
        }

        public bool IsUnread
        {
            get { return _isUnread; }
            set
            {
                if (!SetProperty(ref _isUnread, value)) return;
                OnPropertyChanged("UnreadVisibility");
                OnPropertyChanged("AutomationName");
            }
        }

        public Visibility UnreadVisibility
        {
            get { return _isUnread ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string AutomationName
        {
            get
            {
                var content = string.IsNullOrEmpty(Body)
                              ? Title
                              : LocalizedStrings.Format("SocialFeedItemContentFormat", Title, Body);

                return LocalizedStrings.Format(_isUnread ? "SocialFeedItemUnreadAutomationFormat" : "SocialFeedItemAutomationFormat",
                                               content, TimeFull);
            }
        }

        public bool Contains(string notificationId)
        {
            if (string.IsNullOrEmpty(notificationId)) return false;
            if (string.Equals(Id, notificationId, StringComparison.Ordinal)) return true;

            return Members != null && Members.Any(member => string.Equals(member.Id, notificationId, StringComparison.Ordinal));
        }

        public void RefreshTime(DateTimeOffset now)
        {
            var text = RelativeTime.Short(CreatedAt, now);
            if (string.Equals(text, _timeText, StringComparison.Ordinal)) return;

            _timeText = text;
            OnPropertyChanged("TimeText");
        }

        public static SocialFeedItem FromNotification(SocialNotification notification, bool isUnread)
        {
            if (notification == null) return null;

            var user = notification.User;
            var actor = user == null ? null : user.DisplayName;

            var item = new SocialFeedItem
            {
                Id = notification.Id,
                Glyph = GlyphFor(notification.Type),
                Title = TitleFor(notification, actor),
                Body = BodyFor(notification),
                IsDirect = notification.Type != "app" && IsDirectNote(notification.Note),
                CreatedAt = notification.CreatedAt,
                TimeFull = RelativeTime.Full(notification.CreatedAt),
                ActorName = actor,
                Actor = user,
                AvatarUri = user == null ? null : WebLauncher.TryCreateFetchUri(user.AvatarUrl),
                TargetUrl = TargetUrlFor(notification),
                ThreadNote = ThreadNoteFor(notification),
                OpensActor = notification.Type == "follow" || notification.Type == "followRequestAccepted"
                             || notification.Type == "receiveFollowRequest",
                OpensChatInvitations = notification.Type == "chatRoomInvitationReceived",
                IsFollowRequest = notification.Type == "receiveFollowRequest" && user != null && !string.IsNullOrEmpty(user.Id),
                _isUnread = isUnread
            };
            item._timeText = RelativeTime.Short(item.CreatedAt, DateTimeOffset.Now);
            if (user != null && item.IsFollowRequest) item._requestState = SocialFollowRequestService.StateOf(user.Id);

            return item;
        }

        public static List<SocialFeedItem> FromNotifications(IReadOnlyList<SocialNotification> page, int unreadCount, bool group)
        {
            var items = new List<SocialFeedItem>();
            if (page == null) return items;

            if (!group)
            {
                items.AddRange(page.Select((notification, index) => FromNotification(notification, index < unreadCount))
                                   .Where(item => item != null));
                return items;
            }

            var rows = new List<GroupBuilder>();
            var byKey = new Dictionary<string, GroupBuilder>(StringComparer.Ordinal);
            for (var index = 0; index < page.Count; index++)
            {
                var notification = page[index];
                if (notification == null) continue;

                var key = GroupKeyOf(notification);
                GroupBuilder row;
                if (key == null || !byKey.TryGetValue(key, out row))
                {
                    row = new GroupBuilder(key);
                    rows.Add(row);
                    if (key != null) byKey[key] = row;
                }

                row.Add(notification, index, index < unreadCount);
            }

            items.AddRange(rows.OrderBy(row => row.OldestIndex)
                               .Select(row => FromGroup(row.Members, row.Key, row.IsUnread))
                               .Where(item => item != null));
            return items;
        }

        public static string GroupKeyOf(SocialNotification notification)
        {
            var note = notification == null ? null : notification.Note;
            if (note == null) return null;

            switch (notification.Type)
            {
                case "reaction":
                    return string.IsNullOrEmpty(note.Id) ? null : "reaction:" + note.Id;
                case "renote":
                    {
                        var target = note.Renote ?? note;
                        return string.IsNullOrEmpty(target.Id) ? null : "renote:" + target.Id;
                    }
                default:
                    return null;
            }
        }

        public static SocialFeedItem MergeLive(SocialFeedItem existing, SocialNotification arrived)
        {
            if (existing == null || arrived == null) return null;

            var members = new List<SocialNotification> { arrived };
            if (existing.Members != null) members.AddRange(existing.Members);
            return FromGroup(members, existing.GroupKey, true);
        }

        private static SocialFeedItem FromGroup(IReadOnlyList<SocialNotification> members, string key, bool isUnread)
        {
            if (members == null || members.Count == 0) return null;

            var newest = members[0];
            var oldest = members[members.Count - 1];
            var people = DistinctPeople(members);

            SocialFeedItem item;
            if (people.Count < 2)
            {
                item = FromNotification(newest, isUnread);
                if (item == null) return null;
            }
            else
            {
                var first = people[0];
                item = new SocialFeedItem
                {
                    Glyph = GlyphFor(newest.Type),
                    Title = GroupTitleFor(newest.Type, people),
                    Body = BodyFor(newest),
                    IsDirect = IsDirectNote(newest.Note),
                    CreatedAt = newest.CreatedAt,
                    TimeFull = RelativeTime.Full(newest.CreatedAt),
                    ActorName = first.DisplayName,
                    Actor = first,
                    AvatarUri = WebLauncher.TryCreateFetchUri(first.AvatarUrl),
                    TargetUrl = TargetUrlFor(newest),
                    ThreadNote = ThreadNoteFor(newest),
                    GroupPeople = people.Skip(1).ToList(),
                    GroupReactions = string.Equals(newest.Type, "reaction", StringComparison.Ordinal)
                                     ? ReactionsOf(members)
                                     : s_noReactions,
                    _isGroup = true,
                    _isUnread = isUnread
                };
                item._timeText = RelativeTime.Short(item.CreatedAt, DateTimeOffset.Now);
            }

            item.Id = oldest.Id;
            item.GroupKey = key;
            item.Members = members;
            return item;
        }

        private static IReadOnlyList<SocialUser> DistinctPeople(IEnumerable<SocialNotification> members)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            return members.Select(member => member.User)
                          .Where(user => user != null && seen.Add(user.Id ?? user.Handle ?? ""))
                          .ToList();
        }

        private static IReadOnlyList<SocialFeedReaction> ReactionsOf(IReadOnlyList<SocialNotification> members)
        {
            var note = members[0].Note;
            var reactions = new List<SocialFeedReaction>();
            foreach (var reaction in members.Select(member => member.Reaction).Where(reaction => !string.IsNullOrEmpty(reaction)))
            {
                var existing = reactions.FirstOrDefault(candidate => SocialReactions.AreSame(candidate.Key, reaction));
                if (existing != null)
                {
                    existing.Count++;
                    continue;
                }

                if (reactions.Count >= GroupReactionLimit) continue;

                reactions.Add(new SocialFeedReaction(reaction,
                                                     SocialReactions.ImageUri(reaction, note == null ? null : note.ReactionEmojis,
                                                                              SocialContentService.CachedEmojiMap)));
            }

            return reactions;
        }

        private static string GroupTitleFor(string type, IReadOnlyList<SocialUser> people)
        {
            var renote = string.Equals(type, "renote", StringComparison.Ordinal);
            var first = people[0].DisplayName;
            var second = people[1].DisplayName;
            var others = people.Count - 2;

            if (others == 0)
            {
                return LocalizedStrings.Format(renote ? "SocialNotificationRenoteGroupTwoFormat" : "SocialNotificationReactionGroupTwoFormat",
                                               first, second);
            }

            if (others == 1)
            {
                return LocalizedStrings.Format(renote ? "SocialNotificationRenoteGroupOneMoreFormat" : "SocialNotificationReactionGroupOneMoreFormat",
                                               first, second);
            }

            return LocalizedStrings.Format(renote ? "SocialNotificationRenoteGroupManyFormat" : "SocialNotificationReactionGroupManyFormat",
                                           first, second, others);
        }

        private sealed class GroupBuilder
        {
            private readonly List<SocialNotification> _members = new List<SocialNotification>();

            public GroupBuilder(string key)
            {
                Key = key;
            }

            public string Key { get; private set; }

            public IReadOnlyList<SocialNotification> Members
            {
                get { return _members; }
            }

            public int OldestIndex { get; private set; }

            public bool IsUnread { get; private set; }

            public void Add(SocialNotification notification, int index, bool isUnread)
            {
                _members.Add(notification);
                OldestIndex = index;
                IsUnread |= isUnread;
            }
        }

        public static SocialFeedItem FromNote(SocialNote note)
        {
            if (note == null) return null;

            var user = note.User;
            var actor = user == null ? LocalizedStrings.Get("SocialUnknownUser") : user.DisplayName;

            var item = new SocialFeedItem
            {
                Id = note.Id,
                Glyph = "",
                Title = actor,
                Body = Excerpt(note),
                IsDirect = IsDirectNote(note),
                CreatedAt = note.CreatedAt,
                TimeFull = RelativeTime.Full(note.CreatedAt),
                ActorName = actor,
                Actor = user,
                AvatarUri = user == null ? null : WebLauncher.TryCreateFetchUri(user.AvatarUrl),
                TargetUrl = NoteUrl(note.Id),
                ThreadNote = note
            };
            item._timeText = RelativeTime.Short(item.CreatedAt, DateTimeOffset.Now);

            return item;
        }

        public static string PlainBody(SocialNote note)
        {
            return note == null ? "" : Truncate(MfmText.Preview(note.Text, note.MentionHandles));
        }

        public static string PlainActorName(SocialNote note)
        {
            if (note == null || note.User == null) return LocalizedStrings.Get("SocialUnknownUser");

            var plain = MfmText.PlainName(note.User.Name);
            return string.IsNullOrWhiteSpace(plain) ? note.User.Username : plain;
        }

        private static string GlyphFor(string type)
        {
            switch (type)
            {
                case "reaction": return "";
                case "follow":
                case "receiveFollowRequest": return "";
                case "followRequestAccepted": return "";
                case "mention": return "";
                case "reply": return "";
                case "renote": return "";
                case "quote": return "";
                case "note": return "";
                case "edited": return "";
                case "pollEnded":
                case "pollVote": return "";
                case "achievementEarned": return "";
                case "roleAssigned":
                case "createToken": return "";
                case "login": return "";
                case "app": return "";
                case "exportCompleted": return "";
                case "scheduledNotePosted": return "";
                case "scheduledNoteFailed": return "";
                case "chatRoomInvitationReceived":
                case "groupInvited": return "";
                default: return "";
            }
        }

        private static string TitleFor(SocialNotification notification, string actor)
        {
            var name = actor ?? LocalizedStrings.Get("SocialUnknownUser");

            switch (notification.Type)
            {
                case "follow": return LocalizedStrings.Format("SocialNotificationFollowFormat", name);
                case "receiveFollowRequest": return LocalizedStrings.Format("SocialNotificationFollowRequestFormat", name);
                case "followRequestAccepted": return LocalizedStrings.Format("SocialNotificationFollowAcceptedFormat", name);
                case "mention": return LocalizedStrings.Format("SocialNotificationMentionFormat", name);
                case "reply": return LocalizedStrings.Format("SocialNotificationReplyFormat", name);
                case "renote": return LocalizedStrings.Format("SocialNotificationRenoteFormat", name);
                case "quote": return LocalizedStrings.Format("SocialNotificationQuoteFormat", name);
                case "reaction": return LocalizedStrings.Format("SocialNotificationReactionFormat", name, ReactionText(notification.Reaction));
                case "note": return LocalizedStrings.Format("SocialNotificationNoteFormat", name);
                case "edited": return LocalizedStrings.Format("SocialNotificationEditedFormat", name);
                case "pollVote": return LocalizedStrings.Format("SocialNotificationPollVoteFormat", name);
                case "pollEnded": return LocalizedStrings.Get("SocialNotificationPollEnded");
                case "achievementEarned":
                    {
                        var achievement = SocialAchievements.Title(notification.Achievement);
                        return achievement == null
                               ? LocalizedStrings.Get("SocialNotificationAchievement")
                               : LocalizedStrings.Format("SocialNotificationAchievementFormat", achievement);
                    }
                case "roleAssigned":
                    return string.IsNullOrWhiteSpace(notification.RoleName)
                           ? LocalizedStrings.Get("SocialNotificationRoleAssigned")
                           : LocalizedStrings.Format("SocialNotificationRoleAssignedFormat", notification.RoleName);
                case "login": return LocalizedStrings.Get("SocialNotificationLogin");
                case "createToken": return LocalizedStrings.Get("SocialNotificationCreateToken");
                case "exportCompleted": return LocalizedStrings.Get("SocialNotificationExportCompleted");
                case "scheduledNotePosted": return LocalizedStrings.Get("SocialNotificationScheduledNotePosted");
                case "scheduledNoteFailed": return LocalizedStrings.Get("SocialNotificationScheduledNoteFailed");
                case "chatRoomInvitationReceived":
                    return string.IsNullOrWhiteSpace(notification.RoomName)
                           ? LocalizedStrings.Format("SocialNotificationChatRoomInviteFormat", name)
                           : LocalizedStrings.Format("SocialNotificationChatRoomInviteNamedFormat", name, Collapse(notification.RoomName));
                case "groupInvited": return LocalizedStrings.Get("SocialNotificationChatInvite");
                case "test": return LocalizedStrings.Get("SocialNotificationTest");
                case "app":
                    return string.IsNullOrWhiteSpace(notification.AppHeader)
                           ? LocalizedStrings.Get("SocialNotificationApp")
                           : Collapse(notification.AppHeader);
                default: return LocalizedStrings.Get("SocialNotificationGeneric");
            }
        }

        private static string BodyFor(SocialNotification notification)
        {
            if (notification.Type == "app") return Truncate(Collapse(notification.AppBody));
            if (notification.Type == "achievementEarned") return SocialAchievements.Description(notification.Achievement) ?? "";

            return Excerpt(notification.Note);
        }

        private static string TargetUrlFor(SocialNotification notification)
        {
            switch (notification.Type)
            {
                case "follow":
                case "followRequestAccepted":
                    return UserUrl(notification.User) ?? InstanceUrl("/my/notifications");
                case "receiveFollowRequest":
                    return InstanceUrl("/my/follow-requests");
                case "achievementEarned":
                    return InstanceUrl("/my/achievements");
                case "renote":
                    {
                        var note = notification.Note;
                        if (note != null && note.Renote != null) return NoteUrl(note.Renote.Id);
                        return note == null ? InstanceUrl("/my/notifications") : NoteUrl(note.Id);
                    }
                default:
                    return notification.Note != null
                           ? NoteUrl(notification.Note.Id)
                           : InstanceUrl("/my/notifications");
            }
        }

        private static SocialNote ThreadNoteFor(SocialNotification notification)
        {
            var note = notification.Note;
            if (note == null) return null;

            switch (notification.Type)
            {
                case "renote":
                    return note.Renote ?? note;
                case "mention":
                case "reply":
                case "quote":
                case "reaction":
                case "note":
                case "edited":
                case "pollVote":
                case "pollEnded":
                    return note;
                default:
                    return null;
            }
        }

        private static string Excerpt(SocialNote note)
        {
            if (note == null) return "";

            if (!string.IsNullOrWhiteSpace(note.DisplayContentWarning))
            {
                return Truncate(Collapse(note.DisplayContentWarning));
            }

            if (!string.IsNullOrWhiteSpace(note.Text))
            {
                return Truncate(Collapse(note.Text));
            }

            if (note.Renote != null)
            {
                return Excerpt(note.Renote);
            }

            return "";
        }

        private static bool IsDirectNote(SocialNote note)
        {
            if (note == null) return false;

            return note.IsDirect || (note.Renote != null && note.Renote.IsDirect);
        }

        private static string ReactionText(string reaction)
        {
            if (string.IsNullOrEmpty(reaction)) return "";

            if (reaction.Length > 2 && reaction[0] == ':' && reaction[reaction.Length - 1] == ':')
            {
                var name = reaction.Substring(1, reaction.Length - 2);
                var at = name.IndexOf('@');
                if (at > 0) name = name.Substring(0, at);
                return ":" + name + ":";
            }

            return reaction;
        }

        private static string Collapse(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            StringBuilder builder = new StringBuilder(text.Length);
            bool pendingSpace = false;
            foreach (var ch in text)
            {
                if (char.IsWhiteSpace(ch))
                {
                    pendingSpace = builder.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    builder.Append(' ');
                    pendingSpace = false;
                }
                builder.Append(ch);
            }

            return builder.ToString();
        }

        private static string Truncate(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            var head = TextHelper.FirstTextElements(text, ExcerptTextElements);
            return head.Length < text.Length ? head + "…" : head;
        }

        private static string InstanceUrl(string path)
        {
            return SocialLinks.InstanceUrl(path);
        }

        private static string NoteUrl(string noteId)
        {
            return SocialLinks.NoteUrl(noteId) ?? InstanceUrl("/my/notifications");
        }

        private static string UserUrl(SocialUser user)
        {
            return SocialLinks.UserUrl(user);
        }
    }
}
