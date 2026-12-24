using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    public sealed partial class SocialTagPage : Page, IReleasablePage, IReopenablePage, ITrimmablePage
    {
        private const string SearchUnavailableCode = "UNAVAILABLE";

        private enum ListState
        {
            Loading,
            Ready,
            Empty,
            Failed
        }

        private readonly SocialFeedCollection<SocialNoteItem> _notes;

        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

        private SocialTagArgs _args;

        private string _loadedAccountId;

        private ListState _state = ListState.Loading;

        private int _version;

        private readonly EventHookups _handlers = new EventHookups();

        private bool _released;

        private bool _localOnly;

        private string _fileType;

        private string _failedKey = "SocialTagFailed";

        private bool _filtersReady;

        private readonly SocialFeedCollection<SocialUserItem> _people;

        private bool _showingPeople;

        private bool _notesRequested;

        private bool _peopleRequested;

        private ListState _peopleState = ListState.Loading;

        private int _peopleVersion;

        private bool _selectingTab;

        private bool IsReleased => _released;

        public SocialTagPage()
        {
            this.InitializeComponent();
            ShortcutHints.Hide(this);

            _notes = new SocialFeedCollection<SocialNoteItem>(LoadMoreAsync, SocialFeedPaging.NonEmpty, true);
            _people = new SocialFeedCollection<SocialUserItem>(LoadMorePeopleAsync, SocialFeedPaging.FullPage, false);
            NoteList.ItemsSource = _notes;

            _handlers.Add(() => SocialNoteService.Changed += SocialNoteService_Changed,
                          () => SocialNoteService.Changed -= SocialNoteService_Changed);
        }

        internal bool Shows(string tag)
        {
            return _args != null && !_args.IsSearch && string.Equals(_args.Tag, tag, StringComparison.OrdinalIgnoreCase);
        }

        internal bool ShowsSearch(string query)
        {
            return _args != null && _args.IsSearch && string.Equals(_args.Tag, query, StringComparison.Ordinal);
        }

        internal void SelectSearchTab(bool people)
        {
            if (SearchTabStrip.IsShown()) (people ? PeopleTab : NotesTab).IsChecked = true;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            try
            {
                var args = e.Parameter as SocialTagArgs;
                if (args == null) return;

                _args = args;
                var notesAllowed = !args.IsSearch
                                   || (SocialContentService.CurrentAccountId() != null && SocialPolicies.Current.AllowsNoteSearch);
                _showingPeople = args.IsSearch && (args.StartsWithPeople || !notesAllowed);
                SearchTabStrip.Visibility = args.IsSearch && notesAllowed ? Visibility.Visible : Visibility.Collapsed;
                _selectingTab = true;
                try
                {
                    (_showingPeople ? PeopleTab : NotesTab).IsChecked = true;
                }
                finally
                {
                    _selectingTab = false;
                }

                FilterPanel.Visibility = args.IsSearch ? Visibility.Visible : Visibility.Collapsed;
                ApplyTab();
                _filtersReady = true;
                Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not show the tag", ex);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);

            Release();
        }

        public void Reopen(object parameter)
        {
            try
            {
                SocialThreads.ReturnToProfile(this, parameter);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not return to the profile", ex);
            }
        }

        public void Release()
        {
            if (_released) return;
            _released = true;

            _handlers.Detach();

            try
            {
                _cancellation.Cancel();
                _cancellation.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not cancel pending loads", ex);
            }

            _notes.ReplaceAll(new SocialNoteItem[0], false);
            _people.ReplaceAll(new SocialUserItem[0], false);
        }

        public void Trim()
        {
            if (_released) return;

            _notes.TrimToFirstPage();
            _people.TrimToFirstPage();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_released) return;

                _handlers.Attach();

                RemoveRows(item => item.IsGone || SocialNoteItem.IsHiddenPerson(item, null));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not watch note changes", ex);
            }
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
        }

        private async void SocialNoteService_Changed(object sender, SocialNoteChange change)
        {
            try
            {
                if (change == null) return;

                switch (change.Kind)
                {
                    case SocialNoteChangeKind.Reset:
                    case SocialNoteChangeKind.Deleted:
                    case SocialNoteChangeKind.Unrenoted:
                        break;
                    case SocialNoteChangeKind.RelationChanged:
                        if (!change.Flag) return;
                        break;
                    default:
                        return;
                }

                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    try
                    {
                        if (_released) return;

                        if (change.Kind == SocialNoteChangeKind.Reset)
                        {
                            if (!string.Equals(_loadedAccountId, SocialContentService.CurrentAccountId(), StringComparison.Ordinal))
                            {
                                _notesRequested = false;
                                _peopleRequested = false;
                                Load();
                            }
                        }
                        else if (change.Kind == SocialNoteChangeKind.RelationChanged)
                        {
                            RemoveRows(item => SocialNoteItem.IsHiddenPerson(item, null));
                        }
                        else
                        {
                            RemoveRows(item => SocialNoteItem.IsRemovedBy(item, change));
                        }
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("SocialTagPage: could not apply a note change", ex);
                    }
                });
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: note change handler failed", ex);
            }
        }

        private void RemoveRows(Func<SocialNoteItem, bool> predicate)
        {
            if (_notes.RemoveWhere(predicate) == 0) return;
            if (_notes.Count > 0 || _state != ListState.Ready) return;

            if (_notes.HasMoreItems)
            {
                Load();
            }
            else
            {
                SetState(ListState.Empty);
            }
        }

        private void Load()
        {
            if (_showingPeople) LoadPeople();
            else LoadNotes();
        }

        private async void LoadNotes()
        {
            if (_args == null || _released) return;

            _notesRequested = true;
            var version = ++_version;
            _loadedAccountId = SocialContentService.CurrentAccountId();
            SetState(ListState.Loading);

            try
            {
                var emojiTask = SocialContentService.GetEmojiMapAsync();
                var result = await FetchAsync(null, _cancellation.Token);
                var emojis = await emojiTask;
                if (version != _version || IsReleased) return;

                if (result.Status != SocialApiStatus.Ok)
                {
                    _failedKey = _args.IsSearch && string.Equals(result.ErrorCode, SearchUnavailableCode, StringComparison.Ordinal)
                                 ? "SocialSearchUnavailable"
                                 : _args.IsSearch ? "SocialSearchFailed" : "SocialTagFailed";
                    SetState(ListState.Failed);
                    return;
                }

                var items = SocialNoteItem.CreateAll(result.Value, emojis, false);
                _notes.ReplaceAll(items, result.Value.Count > 0);
                SetState(items.Count == 0 ? ListState.Empty : ListState.Ready);
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("SocialTagPage: tag load cancelled");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: tag load failed", ex);
                if (version == _version && !IsReleased) SetState(ListState.Failed);
            }
        }

        private Task<SocialApiResult<IReadOnlyList<SocialNote>>> FetchAsync(string untilId, CancellationToken cancellationToken)
        {
            return _args.IsSearch
                   ? SocialContentService.FetchSearchNotesAsync(_args.Tag, _localOnly, _fileType, untilId, cancellationToken)
                   : SocialContentService.FetchTagNotesAsync(_args.Tag, untilId, cancellationToken);
        }

        private async Task<IReadOnlyList<SocialNoteItem>> LoadMoreAsync(string untilId, CancellationToken cancellationToken)
        {
            if (_args == null || _released) return null;

            var result = await FetchAsync(untilId, cancellationToken);
            if (result.Status != SocialApiStatus.Ok) return null;

            return SocialNoteItem.CreateAll(result.Value, SocialContentService.CachedEmojiMap, false);
        }

        private void SetState(ListState state)
        {
            _state = state;
            if (!_showingPeople) ApplyState(state);
        }

        private void SetPeopleState(ListState state)
        {
            _peopleState = state;
            if (_showingPeople) ApplyState(state);
        }

        private void ApplyState(ListState state)
        {
            LoadingRing.IsActive = state == ListState.Loading;
            LoadingRing.Visibility = state == ListState.Loading ? Visibility.Visible : Visibility.Collapsed;

            var showPanel = state == ListState.Empty || state == ListState.Failed;
            StatePanel.Visibility = showPanel ? Visibility.Visible : Visibility.Collapsed;
            FooterHost.Visibility = state == ListState.Ready ? Visibility.Collapsed : Visibility.Visible;
            if (!showPanel) return;

            if (state == ListState.Empty)
            {
                StateGlyph.Glyph = _showingPeople ? "" : "";
                var emptyKey = _showingPeople ? "SocialSearchPeopleEmptyFormat"
                               : _args != null && _args.IsSearch ? "SocialSearchEmptyFormat" : "SocialTagEmptyFormat";
                StateText.Text = LocalizedStrings.Format(emptyKey, _args == null ? "" : _args.Tag);
                StateButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                StateGlyph.Glyph = "";
                var unavailable = !_showingPeople && string.Equals(_failedKey, "SocialSearchUnavailable", StringComparison.Ordinal);
                StateText.Text = LocalizedStrings.Get(_showingPeople ? "SocialSearchPeopleFailed" : _failedKey);
                StateButton.Content = LocalizedStrings.Get("SocialRetryButton");
                StateButton.Visibility = unavailable ? Visibility.Collapsed : Visibility.Visible;
            }

            AutomationHelper.AnnounceLiveRegion(StateText);
        }

        private void ApplyTab()
        {
            NoteList.ItemsSource = null;
            NoteList.ItemTemplate = (DataTemplate)Resources[_showingPeople ? "SocialSearchUserTemplate" : "SocialNoteItemTemplate"];
            NoteList.ItemsSource = _showingPeople ? (object)_people : _notes;

            FileTypeBox.Visibility = _showingPeople ? Visibility.Collapsed : Visibility.Visible;
            LocalOnlyBox.Margin = new Thickness(_showingPeople ? 0 : 16, 0, 0, 0);

            if (_args == null) return;

            var search = _args.IsSearch;
            var title = LocalizedStrings.Format(search ? "SocialSearchTitleFormat" : "SocialTagTitleFormat", _args.Tag);
            CaptionText.Text = LocalizedStrings.Format(_showingPeople ? "SocialSearchPeopleCaptionFormat"
                                                       : search ? "SocialSearchCaptionFormat" : "SocialTagCaptionFormat",
                                                       _args.Tag);
            AutomationProperties.SetName(NoteList, title);
        }

        private void SearchTab_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_selectingTab || _args == null || _released) return;

                var people = ReferenceEquals(sender, PeopleTab);
                if (people == _showingPeople) return;

                _showingPeople = people;
                ApplyTab();

                if (people ? !_peopleRequested : !_notesRequested) Load();
                else ApplyState(people ? _peopleState : _state);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not switch the search tab", ex);
            }
        }

        private async void LoadPeople()
        {
            if (_args == null || _released) return;

            _peopleRequested = true;
            var version = ++_peopleVersion;
            SetPeopleState(ListState.Loading);

            try
            {
                var result = await SocialContentService.SearchPeopleAsync(_args.Tag, _localOnly, 0, _cancellation.Token);
                if (version != _peopleVersion || IsReleased) return;

                if (result.Status != SocialApiStatus.Ok)
                {
                    SetPeopleState(ListState.Failed);
                    return;
                }

                var items = SocialUserItem.CreateAll(result.Value, 0);
                _people.ReplaceAll(items, result.Value.Count >= AppConstants.SocialFeedPageSize);
                SetPeopleState(items.Count == 0 ? ListState.Empty : ListState.Ready);
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("SocialTagPage: people search cancelled");
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: people search failed", ex);
                if (version == _peopleVersion && !IsReleased) SetPeopleState(ListState.Failed);
            }
        }

        private async Task<IReadOnlyList<SocialUserItem>> LoadMorePeopleAsync(string untilId, CancellationToken cancellationToken)
        {
            if (_args == null || _released) return null;

            int last;
            var offset = int.TryParse(untilId, NumberStyles.Integer, CultureInfo.InvariantCulture, out last) ? last + 1 : _people.Count;
            var result = await SocialContentService.SearchPeopleAsync(_args.Tag, _localOnly, offset, cancellationToken);
            if (result.Status != SocialApiStatus.Ok) return null;

            return SocialUserItem.CreateAll(result.Value, offset);
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!_filtersReady || _released || _args == null || !_args.IsSearch) return;

                var item = FileTypeBox.SelectedItem as ComboBoxItem;
                var type = item == null ? null : item.Tag as string;
                _fileType = string.IsNullOrEmpty(type) ? null : type;
                _localOnly = LocalOnlyBox.IsOn;
                _notesRequested = false;
                _peopleRequested = false;
                Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not apply the search filters", ex);
            }
        }

        private void FilterSelection_Changed(object sender, SelectionChangedEventArgs e)
        {
            Filter_Changed(sender, e);
        }

        private void StateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if ((_showingPeople ? _peopleState : _state) == ListState.Failed) Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: retry failed", ex);
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Load();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: refresh failed", ex);
            }
        }

        private async void NoteList_ItemClick(object sender, ItemClickEventArgs e)
        {
            try
            {
                var person = e.ClickedItem as SocialUserItem;
                if (person != null)
                {
                    await SocialWindows.ShowUserAsync(person.User);
                    return;
                }

                var item = e.ClickedItem as SocialNoteItem;
                if (item == null) return;

                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { });
                if (MfmInlineBuilder.WasLinkJustInvoked) return;

                if (!SocialThreads.Open(this, item.Note, item.Note.Id, false, SocialThreadTab.Replies))
                {
                    await WebLauncher.LaunchAsync(item.NoteUrl);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTagPage: could not open the note", ex);
            }
        }
    }
}
