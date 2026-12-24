using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage : Page
    {
        private async void FocusSearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            try
            {
                args.Handled = true;
                if (NavSearchBox.Focus(FocusState.Keyboard)) return;

                _menu.IsPaneOpen = true;
                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { });
                NavSearchBox.Focus(FocusState.Keyboard);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: Focus search accelerator failed", ex);
            }
        }

        private void ClearSearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            try
            {
                if (string.IsNullOrEmpty(NavSearchBox.Text)) return;

                _searchDebounce.Cancel();
                NavSearchBox.Text = "";
                NavSearchBox.ItemsSource = null;
                args.Handled = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: Clear search accelerator failed", ex);
            }
        }

        private void NavSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) UpdateSearchSuggestions(sender);
        }

        private void NavSearchInk_TextWritten(object sender, EventArgs e)
        {
            try
            {
                UpdateSearchSuggestions(NavSearchBox);
                NavSearchBox.IsSuggestionListOpen = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not search what was written", ex);
            }
        }

        private void UpdateSearchSuggestions(AutoSuggestBox sender)
        {
            var query = sender.Text.Trim();

            if (string.IsNullOrEmpty(query))
            {
                _searchDebounce.Cancel();
                sender.ItemsSource = null;
                return;
            }

            ApplySearchSuggestions(sender, query, _searchDebounce.Restart());
        }

        private async void ApplySearchSuggestions(AutoSuggestBox sender, string query, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(AppConstants.SearchDebounceMilliseconds);

                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var snapshot = _allSearchItems;

                var profileResult = SearchCatalog.BuildProfileResultItem(ProfileService.CurrentUser);
                var searchResult = SearchCatalog.BuildNoteSearchItem(query) ?? SearchCatalog.BuildPeopleSearchItem(query);
                var lookupResult = SearchCatalog.BuildLookupItem(query);
                var openTag = SearchCatalog.BuildOpenTagItem(query);
                var openTags = openTag == null ? null : new List<SearchItem> { openTag };

                var results = await Task.Run(() => SearchCatalog.BuildSuggestions(query, snapshot, profileResult, searchResult, openTags,
                                                                                  null, lookupResult), cancellationToken);

                if (cancellationToken.IsCancellationRequested) return;

                sender.ItemsSource = results;

                var tagTask = SearchCatalog.TagNameOf(query) == null ? null : FetchTagNamesAsync(query, cancellationToken);
                var peopleTask = SearchCatalog.PeopleQueryOf(query) == null ? null : FetchPeopleAsync(query, cancellationToken);
                if (tagTask == null && peopleTask == null)
                {
                    AnnounceSearchResultCount(results.Count);
                    return;
                }

                var found = tagTask == null ? new string[0] : await tagTask;
                var people = peopleTask == null ? new SocialUser[0] : await peopleTask;
                if (cancellationToken.IsCancellationRequested) return;

                IReadOnlyList<SearchItem> tagItems = openTags;
                if (found.Count > 0)
                {
                    var built = SearchCatalog.BuildTagSearchItems(query, found);
                    if (openTags != null) built.InsertRange(0, openTags);
                    tagItems = built;
                }

                var personItems = SearchCatalog.BuildPersonItems(people);
                if (found.Count > 0 || personItems.Count > 0)
                {
                    results = await Task.Run(() => SearchCatalog.BuildSuggestions(query, snapshot, profileResult, searchResult, tagItems,
                                                                                  personItems, lookupResult), cancellationToken);
                    if (cancellationToken.IsCancellationRequested) return;

                    sender.ItemsSource = results;
                }

                AnnounceSearchResultCount(results.Count);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Debug.WriteLine("MainPage: search superseded before it started");
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: Debounced search failed", ex);
            }
        }

        private static async Task<IReadOnlyList<string>> FetchTagNamesAsync(string query, CancellationToken cancellationToken)
        {
            var name = SearchCatalog.TagNameOf(query);
            if (name == null) return new string[0];

            try
            {
                var token = await MisskeyAuthService.TryGetTokenAsync();
                var result = await SocialApiService.SearchHashtagsAsync(token, name, AppConstants.SearchTagSuggestionLimit + 1, cancellationToken);
                return result.Status == SocialApiStatus.Ok ? result.Value : new string[0];
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: hashtag suggestions failed", ex);
                return new string[0];
            }
        }

        private static async Task<IReadOnlyList<SocialUser>> FetchPeopleAsync(string query, CancellationToken cancellationToken)
        {
            var text = SearchCatalog.PeopleQueryOf(query);
            if (text == null) return new SocialUser[0];

            try
            {
                var result = await SocialContentService.SuggestPeopleAsync(text, cancellationToken);
                return result.Status == SocialApiStatus.Ok ? result.Value : new SocialUser[0];
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: people suggestions failed", ex);
                return new SocialUser[0];
            }
        }

        private async Task OpenLookupAsync(SocialLookupTarget target)
        {
            if (target == null) return;

            if (SocialContentService.CurrentAccountId() == null)
            {
                await WebLauncher.LaunchAsync(target.FallbackUrl);
                return;
            }

            switch (target.Kind)
            {
                case SocialLookupKind.Handle:
                    AutomationHelper.AnnounceStatus(NavSearchBox, LocalizedStrings.Get("SearchLookupWorking"), "FortIndLookup");
                    await WithWaitCursorAsync(() => SocialWindows.ShowUserByHandleAsync(target.Username, target.Host));
                    return;
                case SocialLookupKind.Note:
                    ShowSocialThread(target.NoteId, false);
                    return;
            }

            AutomationHelper.AnnounceStatus(NavSearchBox, LocalizedStrings.Get("SearchLookupWorking"), "FortIndLookup");
            var result = await WithWaitCursorAsync(() => SocialContentService.LookupAsync(target.Link.AbsoluteUri, CancellationToken.None));
            if (result.Status == SocialApiStatus.Ok)
            {
                if (result.Value.Note != null && !string.IsNullOrEmpty(result.Value.Note.Id))
                {
                    ShowSocialThread(result.Value.Note.Id, false);
                    return;
                }

                if (result.Value.User != null && await SocialWindows.ShowUserDetailAsync(result.Value.User)) return;
            }
            else
            {
                AppLog.Warning($"MainPage: a link could not be looked up ({result.Status}, {result.ErrorCode})");
            }

            await WebLauncher.LaunchAsync(target.FallbackUrl);
        }

        private static async Task<T> WithWaitCursorAsync<T>(Func<Task<T>> work)
        {
            CoreWindow window = null;
            CoreCursor previous = null;
            var busy = new object();
            PhoneStatusBar.SetBusy(busy, true);
            try
            {
                window = CoreWindow.GetForCurrentThread();
                if (window != null)
                {
                    previous = window.PointerCursor;
                    window.PointerCursor = new CoreCursor(CoreCursorType.Wait, 0);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not show the wait cursor", ex);
            }

            try
            {
                return await work();
            }
            finally
            {
                PhoneStatusBar.SetBusy(busy, false);
                try
                {
                    if (window != null) window.PointerCursor = previous ?? new CoreCursor(CoreCursorType.Arrow, 0);
                }
                catch (Exception ex)
                {
                    AppLog.Error("MainPage: could not restore the cursor", ex);
                }
            }
        }

        private void AnnounceSearchResultCount(int count)
        {
            string message;
            if (count == 0)
            {
                message = LocalizedStrings.Get("SearchResultsNone");
            }
            else if (count == 1)
            {
                message = LocalizedStrings.Get("SearchResultsOne");
            }
            else
            {
                message = LocalizedStrings.Format("SearchResultsCountFormat", count);
            }

            AutomationHelper.AnnounceStatus(NavSearchBox, message, "FortIndSearchResults");
        }

        private async void NavSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            try
            {
                _searchDebounce.Cancel();

                if (args.ChosenSuggestion != null)
                {
                    var item = args.ChosenSuggestion as SearchItem;
                    if (item != null)
                    {
                        ClosePhoneSearch();
                        await NavigateToSearchItemAsync(item);
                    }
                }
                else
                {
                    var query = (args.QueryText ?? "").Trim();
                    if (!string.IsNullOrEmpty(query))
                    {
                        ClosePhoneSearch();
                        await SubmitFreeTextQueryAsync(query);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: Search query failed", ex);
            }
        }

        private async Task SubmitFreeTextQueryAsync(string query)
        {
            var target = SocialLookupTarget.Parse(query);
            if (target != null)
            {
                await OpenLookupAsync(target);
                return;
            }

            if (SearchCatalog.IsHashedQuery(query))
            {
                var tag = SearchCatalog.TagNameOf(query);
                if (tag != null)
                {
                    ShowTag(tag);
                    return;
                }
            }

            var destinations = SearchCatalog.GetStaticItems();

            var exact = FirstDestination(destinations,
                                         item => string.Equals(item.Title, query, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                NavigateToTag(exact.NavigationTag, exact.SettingsSection);
                return;
            }

            var gameMatches = await AnyGameMatchesAsync(query);
            if (!gameMatches)
            {
                var partial = FirstDestination(destinations, item => SearchCatalog.Matches(item, query));
                if (partial != null)
                {
                    NavigateToTag(partial.NavigationTag, partial.SettingsSection);
                    return;
                }
            }

            if (!gameMatches && ProfileService.CurrentUser != null && query.Length >= 2)
            {
                ShowNoteSearch(query);
                return;
            }

            NavigateToTag(AppConstants.NavigationGames);

            var games = ContentFrame.Content as GamesPage;
            if (games != null)
            {
                games.ShowFiltered(query);
            }
        }

        private static SearchItem FirstDestination(IEnumerable<SearchItem> destinations, Func<SearchItem, bool> predicate)
        {
            return destinations.FirstOrDefault(item => !string.IsNullOrEmpty(item.NavigationTag) && predicate(item));
        }

        private static async Task<bool> AnyGameMatchesAsync(string query)
        {
            var games = await SitemapService.LoadGameItemsAsync();
            foreach (var game in games)
            {
                if (SearchCatalog.Matches(game, query))
                {
                    return true;
                }
            }

            return false;
        }

        private void NavSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
        {
            var item = args.SelectedItem as SearchItem;
            if (item != null)
            {
                var notes = item as NoteSearchItem;
                var tag = item as TagSearchItem;
                var people = item as PeopleSearchItem;
                var lookup = item as LookupSearchItem;
                sender.Text = notes != null ? notes.Query
                              : tag != null ? "#" + tag.Tag
                              : people != null ? people.Query
                              : lookup != null ? lookup.Target.Display
                              : item.Title;
            }
        }

        private void ShowTag(string tag)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(tag)) return;

                if (HoldForUnsavedChanges(() => ShowTag(tag))) return;

                var current = ContentFrame.Content as SocialTagPage;
                if (current != null && current.Shows(tag)) return;

                SelectNavItemForTag(AppConstants.NavigationSocial);
                ClosePaneUnlessExpanded();

                if (!ContentFrame.NavigateDeeper(typeof(SocialTagPage), new SocialTagArgs(SocialContentService.CurrentAccountId(), tag)))
                {
                    AppLog.Warning("MainPage: navigation to the hashtag page returned false");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the hashtag", ex);
            }
        }

        private void ShowNoteSearch(string query)
        {
            ShowSearch(query, false);
        }

        private void ShowSearch(string query, bool people)
        {
            try
            {
                var account = SocialContentService.CurrentAccountId();
                if ((account == null && !people) || string.IsNullOrWhiteSpace(query)) return;

                if (HoldForUnsavedChanges(() => ShowSearch(query, people))) return;

                var current = ContentFrame.Content as SocialTagPage;
                if (current != null && current.ShowsSearch(query))
                {
                    current.SelectSearchTab(people);
                    ClosePaneUnlessExpanded();
                    return;
                }

                SelectNavItemForTag(AppConstants.NavigationSocial);
                ClosePaneUnlessExpanded();

                var args = people ? SocialTagArgs.ForPeopleSearch(account, query) : SocialTagArgs.ForSearch(account, query);
                if (!ContentFrame.NavigateDeeper(typeof(SocialTagPage), args))
                {
                    AppLog.Warning("MainPage: navigation to the note search returned false");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the note search", ex);
            }
        }

        private async Task NavigateToSearchItemAsync(SearchItem item)
        {
            if (item == null)
            {
                Debug.WriteLine("MainPage: NavigateToSearchItemAsync called with null item");
                return;
            }

            var notes = item as NoteSearchItem;
            var tag = item as TagSearchItem;
            var person = item as PersonSearchItem;
            var people = item as PeopleSearchItem;
            var lookup = item as LookupSearchItem;
            if (lookup != null)
            {
                await OpenLookupAsync(lookup.Target);
            }
            else if (person != null)
            {
                await SocialWindows.ShowUserAsync(person.User);
            }
            else if (people != null)
            {
                ShowSearch(people.Query, true);
            }
            else if (notes != null)
            {
                ShowNoteSearch(notes.Query);
            }
            else if (tag != null)
            {
                ShowTag(tag.Tag);
            }
            else if (!string.IsNullOrEmpty(item.Url))
            {
                await WebLauncher.LaunchAsync(item.Url);
            }
            else if (!string.IsNullOrEmpty(item.NavigationTag))
            {
                NavigateToTag(item.NavigationTag, item.SettingsSection);
            }
        }
    }
}
