using System;
using System.Collections.ObjectModel;
using System.Threading;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class SocialChatPage
    {
        private const int MessageSearchMinTypedLength = 2;

        private static readonly TimeSpan MessageSearchDelay = TimeSpan.FromMilliseconds(500);

        private readonly ObservableCollection<SocialChatSearchResult> _searchResults = new ObservableCollection<SocialChatSearchResult>();

        private readonly Debouncer _messageSearchDebounce = new Debouncer();

        private int _messageSearchVersion;

        private string _searchedQuery;

        private bool _searchNeedsSignIn;

        private static string MessageQueryOf(string text)
        {
            var query = (text ?? "").Trim();
            return query.Length > AppConstants.SocialChatSearchMaxLength ? query.Substring(0, AppConstants.SocialChatSearchMaxLength) : query;
        }

        private async void MessageSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
        {
            try
            {
                if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;

                var query = MessageQueryOf(sender.Text);
                if (query.Length == 0)
                {
                    EndMessageSearch();
                    return;
                }

                var token = _messageSearchDebounce.Restart();
                if (query.Length < MessageSearchMinTypedLength) return;
                if (!await Debouncer.WaitAsync(MessageSearchDelay, token)) return;

                RunMessageSearch(query);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialChatPage: could not start the message search", ex);
            }
        }

        private void MessageSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            try
            {
                _messageSearchDebounce.Cancel();
                var query = MessageQueryOf(args.QueryText);
                if (query.Length == 0)
                {
                    EndMessageSearch();
                    return;
                }

                RunMessageSearch(query);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialChatPage: could not search the messages", ex);
            }
        }

        private async void RunMessageSearch(string query)
        {
            var version = ++_messageSearchVersion;
            try
            {
                ShowSearchPanel(true);
                _searchedQuery = query;
                _searchNeedsSignIn = false;
                _searchResults.Clear();
                SetSearchState(true, null, null);
                SearchSummaryText.Text = "";

                var account = _account;
                var result = await SocialChatService.SearchMessagesAsync(query, CancellationToken.None);
                if (version != _messageSearchVersion) return;

                if (result.Status == SocialApiStatus.PermissionDenied)
                {
                    _searchNeedsSignIn = true;
                    SetSearchState(false, LocalizedStrings.Get("SocialChatSearchNeedsSignIn"), LocalizedStrings.Get("SocialSignInAgainButton"));
                    return;
                }

                if (result.Status != SocialApiStatus.Ok)
                {
                    var key = SocialApiService.ConnectionMessageKey(result.Status) ?? "SocialChatSearchFailed";
                    SetSearchState(false, LocalizedStrings.Get(key), LocalizedStrings.Get("SocialRetryButton"));
                    return;
                }

                foreach (var message in result.Value)
                {
                    _searchResults.Add(new SocialChatSearchResult(message, account));
                }

                var count = _searchResults.Count;
                if (count == 0)
                {
                    SetSearchState(false, LocalizedStrings.Format("SocialChatSearchEmptyFormat", query), null);
                    SearchSummaryText.Text = "";
                    return;
                }

                SetSearchState(false, null, null);
                SearchSummaryText.Text = count >= AppConstants.SocialChatSearchLimit
                                         ? LocalizedStrings.Format("SocialChatSearchManyFormat", count)
                                         : count == 1
                                           ? LocalizedStrings.Get("SocialChatSearchOne")
                                           : LocalizedStrings.Format("SocialChatSearchCountFormat", count);
                AutomationHelper.AnnounceStatus(this, SearchSummaryText.Text, "SocialChatSearch");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialChatPage: message search failed", ex);
                if (version == _messageSearchVersion)
                {
                    SetSearchState(false, LocalizedStrings.Get("SocialChatSearchFailed"), LocalizedStrings.Get("SocialRetryButton"));
                }
            }
        }

        private void EndMessageSearch()
        {
            _messageSearchVersion++;
            _messageSearchDebounce.Cancel();
            _searchedQuery = null;
            _searchResults.Clear();
            ShowSearchPanel(false);
        }

        private void ShowSearchPanel(bool searching)
        {
            if (searching && SearchResultList.ItemsSource == null) SearchResultList.ItemsSource = _searchResults;

            SearchPanel.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
            BrowsePanel.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SetSearchState(bool loading, string text, string buttonText)
        {
            SearchLoading.IsActive = loading;
            SearchLoading.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;

            SearchStatePanel.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            SearchStateText.Text = text ?? "";
            SearchStateButton.Content = buttonText ?? "";
            SearchStateButton.Visibility = string.IsNullOrEmpty(buttonText) ? Visibility.Collapsed : Visibility.Visible;
            if (!string.IsNullOrEmpty(text)) AutomationHelper.AnnounceStatus(this, text, "SocialChatSearch");
        }

        private async void SearchStateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_searchNeedsSignIn)
                {
                    await SocialPermissions.OfferSignInAsync(this, SocialSignInPrompt.Chat);
                    return;
                }

                if (!string.IsNullOrEmpty(_searchedQuery)) RunMessageSearch(_searchedQuery);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialChatPage: could not retry the message search", ex);
            }
        }

        private void SearchResultList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var result = e.ClickedItem as SocialChatSearchResult;
            if (result != null) OpenConversation(result.Args);
        }
    }
}
