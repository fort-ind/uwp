using System;
using System.Collections.Generic;
using System.Linq;

namespace Fort.ind_UWP
{
    public static class SearchCatalog
    {
        private static SearchItem[] s_staticItems;

        public static SearchItem[] GetStaticItems()
        {
            var cached = s_staticItems;
            if (cached != null) return cached;

            var items = BuildStaticItems();

            if (LocalizedStrings.IsAvailable)
            {
                s_staticItems = items;
            }

            return items;
        }

        private static SearchItem[] BuildStaticItems()
        {
            var items = new SearchItem[]
            {
                new SearchItem(LocalizedStrings.Get("SearchItemHome"), AppConstants.CategoryMenu, AppConstants.NavigationLatestNews),
                new SearchItem(LocalizedStrings.Get("SearchItemLatestNews"), AppConstants.CategoryMenu, AppConstants.NavigationLatestNews),
                new SearchItem(LocalizedStrings.Get("SearchItemGames"), AppConstants.CategoryMenu, AppConstants.NavigationGames),
                new SearchItem(LocalizedStrings.Get("SearchItemBetaPrograms"), AppConstants.CategoryMenu, AppConstants.NavigationBetas),
                new SearchItem(LocalizedStrings.Get("SearchItemYourProfile"), AppConstants.CategoryMenu, AppConstants.NavigationProfile),
                new SearchItem(LocalizedStrings.Get("SearchItemSocial"), AppConstants.CategoryMenu, AppConstants.NavigationSocial),
                new SearchItem(LocalizedStrings.Get("SearchItemChat"), AppConstants.CategoryMenu, AppConstants.NavigationChat),
                new SearchItem(LocalizedStrings.Get("SearchItemSettings"), AppConstants.CategoryMenu, AppConstants.NavigationSettings),
                SettingsItem("SearchItemDataStorage", AppConstants.SettingsSectionStorage),
                SettingsItem("SearchItemLocalJsonStorage", AppConstants.SettingsSectionStorage),
                SettingsItem("SearchItemClearMediaCache", AppConstants.SettingsSectionStorage),
                SettingsItem("SearchItemDataSaver", AppConstants.SettingsSectionDataSaver),
                SettingsItem("SearchItemLiveTile", AppConstants.SettingsSectionTile),
                SettingsItem("SearchItemRefreshLiveTile", AppConstants.SettingsSectionTile),
                SettingsItem("SearchItemClearLiveTile", AppConstants.SettingsSectionTile),
                SettingsItem("SearchItemWelcomeDialog", AppConstants.SettingsSectionWelcome),
                SettingsItem("SearchItemShowWelcomeDialogAgain", AppConstants.SettingsSectionWelcome),
                SettingsItem("SearchItemAppearance", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemTheme", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemDarkMode", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemLightMode", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemBackgroundColor", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemBackgroundTint", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemApplyTintTo", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemTransparency", AppConstants.SettingsSectionTransparency),
                SettingsItem("SearchItemCustomBackgroundTint", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemAccentColor", AppConstants.SettingsSectionAppearance),
                SettingsItem("SearchItemCheckForUpdates", AppConstants.SettingsSectionAbout),
                SettingsItem("SearchItemPenInk", AppConstants.SettingsSectionInk),
                SettingsItem("SearchItemHandwriting", AppConstants.SettingsSectionInk),
                DeviceKind.IsPhone ? null : SettingsItem("SearchItemInkWithMouse", AppConstants.SettingsSectionInk),
                SettingsItem("SearchItemProfileSettings", AppConstants.SettingsSectionProfile),
                SettingsItem("SearchItemFollowerCountRefresh", AppConstants.SettingsSectionProfile),
                SettingsItem("SearchItemProfileFields", AppConstants.SettingsSectionProfile),
                SettingsItem("SearchItemBirthday", AppConstants.SettingsSectionProfile),
                SettingsItem("SearchItemPhoneSignIn", AppConstants.SettingsSectionPhoneSignIn),
                SettingsItem("SearchItemPrivacy", AppConstants.SettingsSectionPrivacy),
                SettingsItem("SearchItemApproveFollowers", AppConstants.SettingsSectionPrivacy),
                SettingsItem("SearchItemChatPrivacy", AppConstants.SettingsSectionPrivacy),
                SettingsItem("SearchItemSearchEngines", AppConstants.SettingsSectionPrivacy),
                SettingsItem("SearchItemMutedAccounts", AppConstants.SettingsSectionMutedBlocked),
                SettingsItem("SearchItemBlockedAccounts", AppConstants.SettingsSectionMutedBlocked),
                SettingsItem("SearchItemMutedWords", AppConstants.SettingsSectionMutedBlocked),
                SettingsItem("SearchItemMutedInstances", AppConstants.SettingsSectionMutedBlocked),
                SettingsItem("SearchItemPosting", AppConstants.SettingsSectionPosting),
                SettingsItem("SearchItemSensitiveMedia", AppConstants.SettingsSectionPosting),
                SettingsItem("SearchItemOlderNotes", AppConstants.SettingsSectionPrivacy),
                SettingsItem("SearchItemNotificationFilters", AppConstants.SettingsSectionNotificationFilters),
                SettingsItem("SearchItemNotifications", AppConstants.SettingsSectionNotifications),
                SettingsItem("SearchItemLockScreen", AppConstants.SettingsSectionNotifications),
                SettingsItem("SearchItemNotificationBadge", AppConstants.SettingsSectionNotifications),
                SettingsItem("SearchItemBackgroundCheck", AppConstants.SettingsSectionNotifications),
                new SearchItem(LocalizedStrings.Get("SearchItemAccount"), AppConstants.CategoryProfile, AppConstants.NavigationProfile),
                new SearchItem(LocalizedStrings.Get("SearchItemSignIn"), AppConstants.CategoryProfile, AppConstants.NavigationProfile)
            };

            return items.Where(item => item != null && IsAvailable(item.SettingsSection)).ToArray();
        }

        private static bool IsAvailable(string section)
        {
            switch (section)
            {
                case AppConstants.SettingsSectionTransparency: return ApiContracts.Has1709;
                case AppConstants.SettingsSectionPhoneSignIn: return !DeviceKind.IsPhone;
                default: return true;
            }
        }

        private static SearchItem SettingsItem(string titleKey, string section)
        {
            return new SearchItem(LocalizedStrings.Get(titleKey), AppConstants.CategorySettings, AppConstants.NavigationSettings)
            {
                SettingsSection = section
            };
        }

        public static SearchItem BuildProfileResultItem(UserProfile currentUser)
        {
            if (currentUser == null) return null;

            var name = string.IsNullOrWhiteSpace(currentUser.DisplayName)
                       ? currentUser.Username
                       : currentUser.DisplayName;

            return new SearchItem(LocalizedStrings.Format("SearchProfileResultFormat", name),
                                  AppConstants.CategoryProfile,
                                  AppConstants.NavigationProfile);
        }

        public static SearchItem BuildNoteSearchItem(string query)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2) return null;
            if (SocialContentService.CurrentAccountId() == null) return null;
            if (!SocialPolicies.Current.AllowsNoteSearch) return null;

            return new NoteSearchItem(query.Trim(), LocalizedStrings.Format("SearchNotesResultFormat", query.Trim()));
        }

        public static SearchItem BuildPeopleSearchItem(string query)
        {
            var text = PeopleQueryOf(query);
            return text == null ? null : new PeopleSearchItem(text, LocalizedStrings.Format("SearchPeopleResultFormat", text));
        }

        public static string PeopleQueryOf(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;

            var text = query.Trim();
            if (text.Length < 2 || IsHashedQuery(text)) return null;
            if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;

            return text;
        }

        public static SearchItem BuildLookupItem(string query)
        {
            var target = SocialLookupTarget.Parse(query);
            return target == null ? null : new LookupSearchItem(target);
        }

        public static List<SearchItem> BuildPersonItems(IReadOnlyList<SocialUser> people)
        {
            var items = new List<SearchItem>();
            if (people == null) return items;

            items.AddRange(people.Where(person => person != null && !string.IsNullOrEmpty(person.Id))
                                 .Take(AppConstants.SearchPeopleSuggestionLimit)
                                 .Select(person => new PersonSearchItem(person)));
            return items;
        }

        public static string TagNameOf(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;

            var text = query.Trim();
            var hashed = text.StartsWith("#", StringComparison.Ordinal);
            var name = hashed ? text.Substring(1) : text;

            var minimum = hashed ? AppConstants.SearchTagMinHashedLength : AppConstants.SearchTagMinPlainLength;
            if (name.Length < minimum || name.Length > AppConstants.SearchTagMaxLength) return null;

            return name.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-') ? name : null;
        }

        public static bool IsHashedQuery(string query)
        {
            return query != null && query.TrimStart().StartsWith("#", StringComparison.Ordinal);
        }

        public static SearchItem BuildOpenTagItem(string query)
        {
            var name = TagNameOf(query);
            if (name == null || !IsHashedQuery(query)) return null;

            return new TagSearchItem(name, LocalizedStrings.Format("SearchTagOpenFormat", name));
        }

        public static List<SearchItem> BuildTagSearchItems(string query, IReadOnlyList<string> tags)
        {
            var typed = TagNameOf(query);
            var items = new List<SearchItem>();
            if (tags == null) return items;

            foreach (var tag in tags.Where(tag => !string.IsNullOrEmpty(tag)
                                                  && !string.Equals(tag, typed, StringComparison.OrdinalIgnoreCase))
                                    .Take(AppConstants.SearchTagSuggestionLimit))
            {
                items.Add(new TagSearchItem(tag, "#" + tag));
            }

            return items;
        }

        public static List<SearchItem> BuildSuggestions(string query, IReadOnlyList<SearchItem> items, SearchItem profileResult,
                                                        SearchItem notesResult = null, IReadOnlyList<SearchItem> tagResults = null,
                                                        IReadOnlyList<SearchItem> peopleResults = null, SearchItem lookupResult = null)
        {
            var chatEnabled = LabsService.ChatEnabled;
            var filtered = new List<SearchItem>();
            if (lookupResult != null) filtered.Add(lookupResult);

            filtered.AddRange(items.Where(item => Matches(item, query) && (chatEnabled || !IsChatItem(item)))
                                   .Take(AppConstants.SearchSuggestionLimit));

            if (filtered.Count < AppConstants.SearchSuggestionLimit &&
                profileResult != null &&
                Matches(profileResult, query))
            {
                filtered.Add(profileResult);
            }

            if (tagResults != null) filtered.AddRange(tagResults);

            if (peopleResults != null) filtered.AddRange(peopleResults);

            if (notesResult != null) filtered.Add(notesResult);

            return filtered;
        }

        private static bool IsChatItem(SearchItem item)
        {
            return string.Equals(item.NavigationTag, AppConstants.NavigationChat, StringComparison.Ordinal);
        }

        public static bool Matches(SearchItem item, string query)
        {
            if (item == null) return false;

            return (item.Title != null && item.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                   || (item.Category != null && item.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
