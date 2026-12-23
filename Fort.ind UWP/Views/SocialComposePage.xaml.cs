using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    public sealed partial class SocialComposePage : Page, IReleasablePage, IReopenablePage
    {
        private const string QuoteSlotPrefix = "quote:";

        private const string RedraftSlotPrefix = "redraft:";

        private const string ScheduledSlotPrefix = "scheduled:";

        private const double PhoneGutter = 12;

        private readonly Debouncer _sizeDebounce = new Debouncer();

        private SocialComposeArgs _args;

        private string _slot;

        private int _showVersion;

        private bool _finished;

        private bool _released;

        private SocialComposeArgs _waitingArgs;

        private readonly Dictionary<string, ParkedDraft> _parked = new Dictionary<string, ParkedDraft>(StringComparer.Ordinal);

        private sealed class ParkedDraft
        {
            public ParkedDraft(SocialComposeArgs args, SocialComposeDraft draft, IReadOnlyList<SocialAttachmentItem> items)
            {
                Args = args;
                Draft = draft;
                Items = items;
            }

            public SocialComposeArgs Args { get; private set; }

            public SocialComposeDraft Draft { get; private set; }

            public IReadOnlyList<SocialAttachmentItem> Items { get; private set; }
        }

        public SocialComposePage()
        {
            this.InitializeComponent();
            if (DeviceKind.IsPhone) RootGrid.Padding = new Thickness(PhoneGutter);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            var args = e.Parameter as SocialComposeArgs;
            if (args != null) Show(args, null);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);

            if (DeviceKind.IsPhone) Release();
        }

        public void Reopen(object parameter)
        {
            var args = parameter as SocialComposeArgs;
            if (args == null) return;

            if (Composer.IsPosting)
            {
                KeepWaitingRedraft();
                _waitingArgs = args;
                return;
            }

            SaveDraft();
            ParkUploads();
            Show(args, null);
        }

        private void Composer_PostingEnded(object sender, EventArgs e)
        {
            try
            {
                if (!_released && (_waitingArgs != null || (_finished && _parked.Count > 0))) OpenNext();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not open what was waiting for the post", ex);
            }
        }

        private void OpenNext()
        {
            var args = _waitingArgs;
            _waitingArgs = null;
            if (args != null)
            {
                Reopen(args);
                return;
            }

            var next = _parked.First();
            Show(next.Value.Args, next.Key);
        }

        private async void KeepWaitingRedraft()
        {
            var args = _waitingArgs;
            _waitingArgs = null;
            if (args == null || args.Mode != SocialComposeMode.Redraft) return;

            try
            {
                await DraftForAsync(args, await SlotForAsync(args, _parked.ContainsKey(SocialDraftService.NewSlot)));
                await SocialDraftService.FlushAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not keep the redraft", ex);
            }
        }

        private void ParkUploads()
        {
            if (_args == null || _slot == null || _finished) return;

            var items = Composer.ParkUnfinished();
            if (items.Count > 0) _parked[_slot] = new ParkedDraft(_args, Composer.GetDraft(), items);
        }

        private void SaveParked()
        {
            foreach (var pair in _parked.ToList())
            {
                var parked = pair.Value;
                var done = parked.Items.Where(item => item.State == SocialAttachmentState.Done && item.File != null)
                                       .Select(item => item.File)
                                       .ToList();
                if (done.Count == 0) continue;

                SocialDraftService.Save(parked.Args.AccountId, pair.Key, parked.Draft.WithFiles(parked.Draft.Files.Concat(done).ToList()));
                if (done.Count == parked.Items.Count) _parked.Remove(pair.Key);
            }
        }

        private void CancelParked()
        {
            foreach (var item in _parked.Values.SelectMany(parked => parked.Items).Where(item => item.Cancellation != null))
            {
                item.Cancellation.Cancel();
            }

            _parked.Clear();
        }

        public void Release()
        {
            if (_released) return;
            _released = true;

            try
            {
                if (!_finished) SaveDraft();
                SaveParked();
                CancelParked();
                KeepWaitingRedraft();
                Composer.ReleaseUploads();
                FlushDrafts();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not save the draft on close", ex);
            }
        }

        private static async void FlushDrafts()
        {
            try
            {
                await SocialDraftService.FlushAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not write the drafts", ex);
            }
        }

        public static string TitleFor(SocialComposeMode mode)
        {
            switch (mode)
            {
                case SocialComposeMode.Quote: return LocalizedStrings.Get("WindowTitleQuote");
                case SocialComposeMode.Edit: return LocalizedStrings.Get("WindowTitleEditNote");
                case SocialComposeMode.Scheduled: return LocalizedStrings.Get("WindowTitleEditScheduled");
                default: return LocalizedStrings.Get("WindowTitleNewNote");
            }
        }

        private async void Show(SocialComposeArgs args, string parkedSlot)
        {
            var version = ++_showVersion;
            try
            {
                _args = args;
                _finished = false;

                if (!SocialContentService.IsCurrentAccount(args.AccountId))
                {
                    WindowManagerService.CloseCurrentWindow();
                    return;
                }

                WindowManagerService.SetCurrentWindowTitle(TitleFor(args.Mode));

                var slot = parkedSlot ?? await SlotForAsync(args, _parked.ContainsKey(SocialDraftService.NewSlot));
                ParkedDraft parked;
                _parked.TryGetValue(slot, out parked);
                var draft = parkedSlot != null && parked != null
                            ? await SocialDraftService.LoadAsync(args.AccountId, slot) ?? parked.Draft
                            : await DraftForAsync(args, slot);
                if (version != _showVersion || _released) return;

                _slot = slot;

                var note = args.Note;
                var quote = args.Mode == SocialComposeMode.Quote ? note
                            : note != null && note.Renote != null && !note.IsPureRenote ? note.Renote
                            : null;
                var editing = args.Mode == SocialComposeMode.Edit ? note : null;

                var replaces = args.ScheduledNote == null ? null : args.ScheduledNote.Id;
                Composer.Load(draft, new SocialComposeContext(SocialComposerMode.Window, null, quote, editing, replaces));

                if (parked != null)
                {
                    _parked.Remove(slot);
                    Composer.Unpark(parked.Items);
                }

                if ((args.Mode == SocialComposeMode.Edit || args.Mode == SocialComposeMode.Redraft)
                    && note != null && note.Visibility == SocialPostService.DirectVisibility && draft.Recipients.Count == 0)
                {
                    Composer.AddRecipients(note.VisibleUserIds);
                }

                Composer.FocusEditor();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not open the composer", ex);
            }
        }

        private static async Task<string> SlotForAsync(SocialComposeArgs args, bool isNewSlotParked)
        {
            var noteId = args.Note == null ? "" : args.Note.Id;
            switch (args.Mode)
            {
                case SocialComposeMode.Scheduled:
                    return ScheduledSlotPrefix + (args.ScheduledNote == null ? "" : args.ScheduledNote.Id);
                case SocialComposeMode.Quote:
                    return QuoteSlotPrefix + noteId;
                case SocialComposeMode.Edit:
                    return SocialDraftService.EditSlot(noteId);
                case SocialComposeMode.Redraft:
                    var existing = await SocialDraftService.LoadAsync(args.AccountId, SocialDraftService.NewSlot);
                    return !isNewSlotParked && (existing == null || existing.IsEmpty) ? SocialDraftService.NewSlot : RedraftSlotPrefix + noteId;
                default:
                    return SocialDraftService.NewSlot;
            }
        }

        private static async Task<SocialComposeDraft> DraftForAsync(SocialComposeArgs args, string slot)
        {
            var saved = await SocialDraftService.LoadAsync(args.AccountId, slot);

            switch (args.Mode)
            {
                case SocialComposeMode.Scheduled:
                    return saved ?? (args.ScheduledNote == null ? SocialComposeDraft.Empty : args.ScheduledNote.ToDraft());
                case SocialComposeMode.Edit:
                    return saved ?? SocialComposeDraft.FromNote(args.Note, null, true);
                case SocialComposeMode.Redraft:
                    if (args.Note == null) return saved ?? SocialComposeDraft.Empty;
                    var redraft = SocialComposeDraft.FromNote(args.Note, null, false);
                    SocialDraftService.Save(args.AccountId, slot, redraft);
                    return redraft;
                case SocialComposeMode.Quote:
                    if (saved != null) return saved;
                    return SocialComposeDraft.Create("", null, LastVisibility(), LastLocalOnly(), null, null, null, null,
                                                     args.Note == null ? null : args.Note.Id, null, null);
                default:
                    return saved ?? SocialComposeDraft.Create("", null, LastVisibility(), LastLocalOnly(), null, null, null, null, null, null, null);
            }
        }

        internal static string LastVisibility()
        {
            var stored = AppSettings.ReadString(AppConstants.SettingSocialLastVisibility, null);
            switch (stored)
            {
                case SocialNoteActionService.HomeVisibility:
                case SocialNoteActionService.FollowersVisibility:
                case SocialPostService.DirectVisibility:
                    return stored;
                default:
                    return SocialNoteActionService.PublicVisibility;
            }
        }

        internal static bool LastLocalOnly()
        {
            return AppSettings.ReadBool(AppConstants.SettingSocialLastLocalOnly, false);
        }

        internal static void RememberVisibility(SocialComposeDraft draft)
        {
            AppSettings.Write(AppConstants.SettingSocialLastVisibility, draft.Visibility);
            AppSettings.Write(AppConstants.SettingSocialLastLocalOnly, draft.LocalOnly);
        }

        private void SaveDraft()
        {
            if (_args == null || _slot == null || _finished) return;

            var draft = Composer.GetDraft();
            if (_args.Mode == SocialComposeMode.Edit && draft.MatchesNote(_args.Note))
            {
                SocialDraftService.Remove(_args.AccountId, _slot);
                return;
            }

            SocialDraftService.Save(_args.AccountId, _slot, draft);
        }

        private void Composer_DraftChanged(object sender, EventArgs e)
        {
            try
            {
                SaveDraft();
                SaveParked();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not save the draft", ex);
            }
        }

        private void Composer_Posted(object sender, SocialNote note)
        {
            try
            {
                var draft = Composer.GetDraft();
                if (_args.Mode != SocialComposeMode.Edit) RememberVisibility(draft);

                Finish();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not finish after posting", ex);
            }
        }

        private void Composer_Scheduled(object sender, DateTimeOffset when)
        {
            try
            {
                RememberVisibility(Composer.GetDraft());
                Finish();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not finish after scheduling", ex);
            }
        }

        private void Composer_Discarded(object sender, EventArgs e)
        {
            Finish();
        }

        private void Finish()
        {
            _finished = true;
            if (_args != null && _slot != null) SocialDraftService.Remove(_args.AccountId, _slot);
            _slot = null;
            SaveParked();
            FlushDrafts();
            if (_released) return;

            if (_waitingArgs == null && _parked.Count == 0)
            {
                WindowManagerService.CloseCurrentWindow();
            }
            else if (!Composer.IsPosting)
            {
                OpenNext();
            }
        }

        private void Page_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (WindowManagerService.SupportsWindows) RememberSize(_sizeDebounce.Restart());
        }

        private async void RememberSize(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(AppConstants.SocialComposeSizeSaveDelayMilliseconds);
                if (cancellationToken.IsCancellationRequested || _released) return;

                var bounds = Window.Current.Bounds;
                if (bounds.Width < AppConstants.SocialComposeMinWidth || bounds.Height < AppConstants.SocialComposeMinHeight) return;

                AppSettings.Write(AppConstants.SettingSocialComposeWindowSize,
                                  string.Format(CultureInfo.InvariantCulture, "{0:0},{1:0}", bounds.Width, bounds.Height));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialComposePage: could not remember the window size", ex);
            }
        }

        public static Size RememberedSize()
        {
            var stored = AppSettings.ReadString(AppConstants.SettingSocialComposeWindowSize, null);
            if (!string.IsNullOrEmpty(stored))
            {
                var parts = stored.Split(',');
                double width, height;
                if (parts.Length == 2
                    && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out height)
                    && width >= AppConstants.SocialComposeMinWidth && height >= AppConstants.SocialComposeMinHeight)
                {
                    return new Size(width, height);
                }
            }

            return new Size(AppConstants.SocialComposeWindowWidth, AppConstants.SocialComposeWindowHeight);
        }
    }
}
