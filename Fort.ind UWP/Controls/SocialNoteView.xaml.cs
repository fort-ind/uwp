using System;
using System.Collections.Generic;
using System.ComponentModel;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public enum SocialNotePresentation
    {
        Row,
        Focused
    }

    public sealed partial class SocialNoteView : UserControl
    {
        private const int SingleDecodeWidth = 640;

        private const int GridDecodeWidth = 360;

        private const double TileWidth = 276;

        private const double TallTileHeight = 311;

        private const double ShortTileHeight = 154;

        private const int BlurhashSize = 32;

        private const int VideoPosterBlurhashHeight = 18;

        private const double MaximumSingleHeight = 400;

        private const double QuoteAvatarSize = 20;

        private const int LinkThumbnailSize = 64;

        private const int TickerIconSize = 14;

        private const double TickerGap = 6;

        private const double TickerTextMaxWidth = 160;

        private const int ReactedEmojiHeight = 16;

        [ThreadStatic]
        private static AccessibilitySettings t_accessibility;

        private Grid _tickerChip;

        private Border _tickerBar;

        private Image _tickerIcon;

        private TextBlock _tickerText;

        private static readonly Color ScrimColor = Color.FromArgb(0x99, 0, 0, 0);

        public static readonly DependencyProperty ItemProperty =
            DependencyProperty.Register("Item", typeof(SocialNoteItem), typeof(SocialNoteView),
                                        new PropertyMetadata(null, OnItemChanged));

        public static readonly DependencyProperty PresentationProperty =
            DependencyProperty.Register("Presentation", typeof(SocialNotePresentation), typeof(SocialNoteView),
                                        new PropertyMetadata(SocialNotePresentation.Row, OnItemChanged));

        private readonly List<MediaTile> _tiles = new List<MediaTile>();

        private readonly List<int> _gridIndexes = new List<int>();

        private readonly List<int> _audioIndexes = new List<int>();

        private readonly List<SocialAudioBar> _bars = new List<SocialAudioBar>();

        private SocialNoteItem _subscribed;

        private bool _isLoaded;

        private int _drawnVersion;

        private int _drawnContentVersion;

        private SocialLinkPreview _drawnPreview;

        private SocialLinkPreviewHold _drawnPreviewHold;

        private int _mediaShown;

        private double _singleAspect = 9.0 / 16.0;

        public SocialNoteView()
        {
            this.InitializeComponent();

            Loaded += SocialNoteView_Loaded;
            Unloaded += SocialNoteView_Unloaded;
        }

        public SocialNoteItem Item
        {
            get { return (SocialNoteItem)GetValue(ItemProperty); }
            set { SetValue(ItemProperty, value); }
        }

        public SocialNotePresentation Presentation
        {
            get { return (SocialNotePresentation)GetValue(PresentationProperty); }
            set { SetValue(PresentationProperty, value); }
        }

        private bool IsFocused
        {
            get { return Presentation == SocialNotePresentation.Focused; }
        }

        private static void OnItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = d as SocialNoteView;
            if (view == null) return;

            try
            {
                view.Bind(view.Item);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not show a note", ex);
            }
        }

        private void SocialNoteView_Loaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            Subscribe(Item);

            try
            {
                CatchUp(Item);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not catch up with a note", ex);
            }
        }

        private void SocialNoteView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (this.IsLoadedNow()) return;

            _isLoaded = false;
            Subscribe(null);

            try
            {
                SocialMediaLightbox.CloseFor(this);
                StopVideos();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not stop the note's media", ex);
            }
        }

        private void Subscribe(SocialNoteItem item)
        {
            if (ReferenceEquals(_subscribed, item)) return;

            if (_subscribed != null) _subscribed.PropertyChanged -= Item_PropertyChanged;
            _subscribed = item;
            if (_subscribed != null) _subscribed.PropertyChanged += Item_PropertyChanged;
        }

        private void CatchUp(SocialNoteItem item)
        {
            if (item == null || item.Version == _drawnVersion) return;

            if (item.ContentVersion != _drawnContentVersion)
            {
                Bind(item);
                return;
            }

            MarkDrawn(item);
            TimeTextBlock.Text = item.TimeText ?? "";
            ApplyDeleted(item);
            RenderCounts(item);
            RenderReactions(item);
            RenderPoll(item);
            ApplyContentWarning(item);
            ApplyMuted(item);
            if (item.LinkPreviewHold != _drawnPreviewHold
                || !ReferenceEquals(item.IsHidden || item.IsMuted ? null : item.LinkPreview, _drawnPreview))
            {
                RenderLinkCard(item);
            }
        }

        private void MarkDrawn(SocialNoteItem item)
        {
            _drawnVersion = item.Version;
            _drawnContentVersion = item.ContentVersion;
        }

        private void Bind(SocialNoteItem item)
        {
            SocialMediaLightbox.CloseFor(this);
            Subscribe(_isLoaded ? item : null);
            if (item == null) return;

            MarkDrawn(item);
            ApplyDepth(item);
            RenderContext(item);
            RenderHeader(item);
            RenderContent(item);
            RenderReactions(item);
            RenderCounts(item);
            RenderContinuation(item);
            ApplyDeleted(item);
            ApplyMuted(item);

            item.RequestLinkPreview();
        }

        private void Item_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            try
            {
                var item = sender as SocialNoteItem;
                if (item == null || !ReferenceEquals(item, Item)) return;

                if (e.PropertyName != "Note") MarkDrawn(item);

                switch (e.PropertyName)
                {
                    case "Note":
                        Bind(item);
                        break;
                    case "TimeText":
                        TimeTextBlock.Text = item.TimeText ?? "";
                        break;
                    case "IsContentRevealed":
                        ApplyContentWarning(item);
                        break;
                    case "IsMediaRevealed":
                        RenderMedia(item);
                        break;
                    case "IsMuteRevealed":
                        RenderMedia(item);
                        RenderLinkCard(item);
                        ApplyMuted(item);
                        item.RequestLinkPreview();
                        break;
                    case "LinkPreview":
                    case "LinkPreviewHold":
                        RenderLinkCard(item);
                        break;
                    case "Reactions":
                        RenderCounts(item);
                        RenderReactions(item);
                        break;
                    case "RepliesCount":
                    case "RenoteCount":
                    case "IsRenotedByMe":
                        RenderCounts(item);
                        break;
                    case "Poll":
                    case "IsPollRevealed":
                        RenderPoll(item);
                        break;
                    case "IsDeleted":
                        ApplyDeleted(item);
                        RenderCounts(item);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not update a note", ex);
            }
        }

        private void RenderContext(SocialNoteItem item)
        {
            if (!item.IsPinned && item.Renoter == null && !item.IsReply && item.ReactedWith == null)
            {
                if (ContextPanel != null) ContextPanel.Visibility = Visibility.Collapsed;
                return;
            }

            if (ContextPanel == null) FindName("ContextPanel");
            PinnedLine.Visibility = item.IsPinned ? Visibility.Visible : Visibility.Collapsed;
            RenderReacted(item.ReactedWith);

            if (item.Renoter != null)
            {
                RenoterText.Text = LocalizedStrings.Format("SocialRenotedByFormat", item.RenoterName);
                RenoterButton.Visibility = Visibility.Visible;
            }
            else
            {
                RenoterButton.Visibility = Visibility.Collapsed;
            }

            if (item.IsReply)
            {
                ReplyToText.Text = item.ReplyToUser != null
                                   ? LocalizedStrings.Format("SocialReplyingToFormat", item.ReplyToUser.Handle)
                                   : LocalizedStrings.Get("SocialReplyingToNote");
                ReplyToButton.IsHitTestVisible = item.ReplyToUser != null;
                ReplyToButton.Visibility = Visibility.Visible;
            }
            else
            {
                ReplyToButton.Visibility = Visibility.Collapsed;
            }

            ContextPanel.Visibility = Visibility.Visible;
        }

        private void RenderReacted(SocialFeedReaction reaction)
        {
            if (reaction == null)
            {
                ReactedLine.Visibility = Visibility.Collapsed;
                return;
            }

            var image = reaction.ImageUri;
            ReactedEmojiImage.Source = image == null ? null : RemoteImage.Load(image, 0, ReactedEmojiHeight);
            ReactedEmojiImage.Visibility = image == null ? Visibility.Collapsed : Visibility.Visible;
            ReactedEmojiText.Text = image == null ? reaction.Text : "";
            ReactedEmojiText.Visibility = image == null ? Visibility.Visible : Visibility.Collapsed;
            ReactedLine.Visibility = Visibility.Visible;
        }

        private void RenderTicker(SocialNoteItem item)
        {
            var author = item.Author;
            if (author == null || string.IsNullOrWhiteSpace(author.Host))
            {
                if (_tickerChip != null) _tickerChip.Visibility = Visibility.Collapsed;
                return;
            }

            if (_tickerChip == null) BuildTickerChip();

            var instance = author.Instance;
            var name = instance == null ? author.Host : instance.DisplayName(author.Host);
            _tickerText.Text = name;

            ServerIcon.Show(_tickerIcon, instance, TickerIconSize);

            Color tint;
            var tinted = instance != null && !IsHighContrast && ColorHelper.TryHexToColor(instance.ThemeColor, out tint);
            _tickerBar.Background = tinted ? new SolidColorBrush(tint) : null;
            _tickerBar.Visibility = tinted ? Visibility.Visible : Visibility.Collapsed;

            ToolTipService.SetToolTip(_tickerChip, LocalizedStrings.Format("SocialTickerTooltipFormat", name, author.Host));
            _tickerChip.Visibility = Visibility.Visible;
        }

        private void BuildTickerChip()
        {
            _tickerBar = new Border
            {
                Width = 3,
                Margin = new Thickness(0, 1, 5, 1)
            };

            _tickerIcon = new Image
            {
                Width = TickerIconSize,
                Height = TickerIconSize,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Stretch = Stretch.Uniform
            };
            AutomationProperties.SetAccessibilityView(_tickerIcon, Windows.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

            _tickerText = new TextBlock
            {
                Style = StyleOf("CaptionTextBlockStyle"),
                FontWeight = Windows.UI.Text.FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = TickerTextMaxWidth
            };
            BindingOperations.SetBinding(_tickerText, TextBlock.ForegroundProperty,
                                         new Binding { Source = TimeTextBlock, Path = new PropertyPath("Foreground") });

            _tickerChip = new Grid
            {
                Background = new SolidColorBrush(Colors.Transparent),
                Margin = new Thickness(TickerGap, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _tickerChip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _tickerChip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _tickerChip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_tickerIcon, 1);
            Grid.SetColumn(_tickerText, 2);
            _tickerChip.Children.Add(_tickerBar);
            _tickerChip.Children.Add(_tickerIcon);
            _tickerChip.Children.Add(_tickerText);
            NameLine.Children.Insert(1, _tickerChip);
        }

        private static bool IsHighContrast
        {
            get
            {
                try
                {
                    return (t_accessibility ?? (t_accessibility = new AccessibilitySettings())).HighContrast;
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialNoteView: could not read the high contrast setting", ex);
                    return false;
                }
            }
        }

        private void RenderHeader(SocialNoteItem item)
        {
            AvatarPicture.DisplayName = item.AuthorName ?? "";
            AvatarPicture.ProfilePicture = item.Avatar;
            RenderPresence(item.Author == null ? SocialOnlineStatus.Unknown : item.Author.OnlineStatus);

            var viewLabel = LocalizedStrings.Format("SocialMenuViewUserFormat", item.AuthorHandle);
            AutomationProperties.SetName(AvatarButton, viewLabel);
            ToolTipService.SetToolTip(AvatarButton, viewLabel);

            MfmInlineBuilder.Fill(NameText, item.NameSegments, false, MfmInlineBuilder.NameEmojiSize);
            RenderTicker(item);
            HandleText.Text = item.AuthorHandle ?? "";

            if (string.IsNullOrEmpty(item.VisibilityGlyph))
            {
                if (VisibilityIcon != null) VisibilityIcon.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (VisibilityIcon == null)
                {
                    FindName("VisibilityIcon");
                    PanelGap.Refresh(HeaderGrid);
                }

                VisibilityIcon.Glyph = item.VisibilityGlyph;
                ToolTipService.SetToolTip(VisibilityIcon, item.VisibilityName);
                AutomationProperties.SetName(VisibilityIcon, item.VisibilityName ?? "");
                VisibilityIcon.Visibility = Visibility.Visible;
            }

            TimeTextBlock.Text = item.TimeText ?? "";
            ToolTipService.SetToolTip(TimeTextBlock, string.IsNullOrEmpty(item.TimeFull) ? null : item.TimeFull);
            TimeTextBlock.Visibility = IsFocused ? Visibility.Collapsed : Visibility.Visible;

            var edited = item.IsEdited;
            RenderEdited(edited && !IsFocused ? item.EditedTimeFull : null);

            if (IsFocused)
            {
                if (FocusedDateText == null) FindName("FocusedDateText");
                FocusedDateText.Text = edited
                                       ? LocalizedStrings.Format("SocialNoteFocusedEditedDateFormat", item.TimeFull, item.EditedTimeFull)
                                       : item.TimeFull ?? "";
                FocusedDateText.Visibility = Visibility.Visible;
            }
            else if (FocusedDateText != null)
            {
                FocusedDateText.Visibility = Visibility.Collapsed;
            }
        }

        private void RenderPresence(SocialOnlineStatus status)
        {
            if (PresenceDot == null)
            {
                if (status == SocialOnlineStatus.Unknown) return;
                FindName("PresenceDot");
            }

            PresenceDot.Status = status;
        }

        private void RenderEdited(string editedTime)
        {
            if (editedTime == null)
            {
                if (EditedButton != null) EditedButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (EditedButton == null)
            {
                FindName("EditedButton");
                PanelGap.Refresh(HeaderGrid);
            }

            ToolTipService.SetToolTip(EditedButton, LocalizedStrings.Format("SocialNoteEditedButtonTooltipFormat", editedTime));
            EditedButton.Visibility = Visibility.Visible;
        }

        private void ApplyDepth(SocialNoteItem item)
        {
            var depth = IsFocused ? 0 : Math.Min(item.Depth, AppConstants.SocialThreadReplyDepthLimit);
            var indent = AppConstants.SocialThreadIndent;

            RowGrid.Margin = new Thickness(depth * indent, 0, 0, 0);
            if (depth == 0)
            {
                if (ThreadLines != null) ThreadLines.Visibility = Visibility.Collapsed;
                return;
            }

            if (ThreadLines == null) FindName("ThreadLines");

            while (ThreadLines.Children.Count < depth)
            {
                var line = new Windows.UI.Xaml.Shapes.Rectangle
                {
                    Width = 2,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Margin = new Thickness(ThreadLines.Children.Count * indent + indent / 2 - 1, 0, 0, 0)
                };
                BindingOperations.SetBinding(line, Windows.UI.Xaml.Shapes.Shape.FillProperty,
                                             new Binding { Source = RowGrid, Path = new PropertyPath("BorderBrush") });
                ThreadLines.Children.Add(line);
            }

            for (var i = 0; i < ThreadLines.Children.Count; i++)
            {
                ThreadLines.Children[i].Visibility = i < depth ? Visibility.Visible : Visibility.Collapsed;
            }

            ThreadLines.Width = depth * indent;
            ThreadLines.Visibility = Visibility.Visible;
        }

        private void RenderContinuation(SocialNoteItem item)
        {
            var label = IsFocused || item.IsDeleted
                        ? null
                        : item.ContinueThreadCount > 0
                          ? LocalizedStrings.Format(item.ContinueThreadCount == 1 ? "SocialThreadMoreReplyOne" : "SocialThreadMoreRepliesFormat",
                                                    CountText.Format(item.ContinueThreadCount))
                          : item.ContinuesDeeper ? LocalizedStrings.Get("SocialThreadContinue") : null;

            if (label == null)
            {
                if (ContinueThreadButton != null) ContinueThreadButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (ContinueThreadButton == null) FindName("ContinueThreadButton");
            ContinueThreadButton.Content = label;
            ContinueThreadButton.Visibility = Visibility.Visible;
        }

        private void ApplyDeleted(SocialNoteItem item)
        {
            var deleted = item.IsDeleted;
            if (deleted && DeletedLine == null) FindName("DeletedLine");
            if (DeletedLine != null) DeletedLine.Visibility = deleted ? Visibility.Visible : Visibility.Collapsed;

            if (deleted)
            {
                if (ContentWarningPanel != null) ContentWarningPanel.Visibility = Visibility.Collapsed;
                ContentPanel.Visibility = Visibility.Collapsed;
                ActionBar.Visibility = Visibility.Collapsed;
                if (ReactionChips != null) ReactionChips.Visibility = Visibility.Collapsed;
                if (ContinueThreadButton != null) ContinueThreadButton.Visibility = Visibility.Collapsed;
                SocialMediaLightbox.CloseFor(this);
                StopVideos();
                ClearAudio();
                return;
            }

            ActionBar.Visibility = item.IsReadOnly ? Visibility.Collapsed : Visibility.Visible;
            ShowContentWarning(item);
            ApplyContentWarning(item);
        }

        private void EditedButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                SocialEditHistoryView.ShowAt(EditedButton, Item);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the edit history", ex);
            }
        }

        internal static Style StyleOf(string key)
        {
            try
            {
                object value;
                return Application.Current.Resources.TryGetValue(key, out value) ? value as Style : null;
            }
            catch (Exception ex)
            {
                AppLog.Error($"SocialNoteView: style {key} unavailable", ex);
                return null;
            }
        }

        private void ApplyMuted(SocialNoteItem item)
        {
            var muted = item.IsMuted && !item.IsDeleted;
            if (muted && MutedPanel == null) FindName("MutedPanel");

            if (muted)
            {
                MutedText.Text = LocalizedStrings.Format("SocialNoteMutedFormat", string.Join(", ", item.MutedWords));
                MutedButton.Content = LocalizedStrings.Get("SocialShowContent");
                MutedButton.IsExpanded = false;
            }

            if (MutedPanel != null) MutedPanel.Visibility = muted ? Visibility.Visible : Visibility.Collapsed;
            NoteBody.Visibility = muted ? Visibility.Collapsed : Visibility.Visible;
        }

        private void MutedButton_Click(object sender, RoutedEventArgs e)
        {
            var item = Item;
            if (item != null) item.IsMuteRevealed = true;
        }

        private void ShowContentWarning(SocialNoteItem item)
        {
            if (!item.HasContentWarning)
            {
                if (ContentWarningPanel != null) ContentWarningPanel.Visibility = Visibility.Collapsed;
                return;
            }

            if (ContentWarningPanel == null) FindName("ContentWarningPanel");
            ContentWarningText.Text = item.ContentWarning ?? "";
            ContentWarningPanel.Visibility = Visibility.Visible;
        }

        private void RenderContent(SocialNoteItem item)
        {
            ShowContentWarning(item);

            var bodyStyle = StyleOf(IsFocused ? "SocialFocusedBodyRichTextBlockStyle" : "BodyRichTextBlockStyle");
            if (bodyStyle != null && !ReferenceEquals(BodyText.Style, bodyStyle)) BodyText.Style = bodyStyle;

            if (item.BodySegments.Count > 0)
            {
                MfmInlineBuilder.Fill(BodyText, item.BodySegments, true, MfmInlineBuilder.BodyEmojiSize);
                BodyText.Visibility = Visibility.Visible;
            }
            else
            {
                BodyText.Blocks.Clear();
                BodyText.Visibility = Visibility.Collapsed;
            }

            if (item.IsHidden && HiddenLine == null) FindName("HiddenLine");
            if (HiddenLine != null) HiddenLine.Visibility = item.IsHidden ? Visibility.Visible : Visibility.Collapsed;

            RenderPoll(item);
            RenderMedia(item);
            RenderLinkCard(item);
            RenderQuote(item);
            ApplyContentWarning(item);
        }

        private void ApplyContentWarning(SocialNoteItem item)
        {
            if (item.IsDeleted) return;

            var revealed = !item.HasContentWarning || item.IsContentRevealed;
            ContentPanel.Visibility = revealed ? Visibility.Visible : Visibility.Collapsed;

            if (item.HasContentWarning)
            {
                if (ContentWarningPanel == null) FindName("ContentWarningPanel");
                ContentWarningButton.Content = LocalizedStrings.Get(item.IsContentRevealed ? "SocialHideContent" : "SocialShowContent");
                ContentWarningButton.IsExpanded = item.IsContentRevealed;
            }
        }

        private void RenderMedia(SocialNoteItem item)
        {
            var files = item.IsHidden || item.IsMuted ? null : item.Media;
            _gridIndexes.Clear();
            _audioIndexes.Clear();
            if (files != null)
            {
                for (var i = 0; i < files.Count; i++)
                {
                    if (files[i].Kind == SocialDriveFileKind.Audio) _audioIndexes.Add(i);
                    else _gridIndexes.Add(i);
                }
            }

            RenderMediaGrid(item, files);
            RenderAudio(item, files);
        }

        private void RenderMediaGrid(SocialNoteItem item, IReadOnlyList<SocialDriveFile> files)
        {
            if (_gridIndexes.Count == 0)
            {
                _mediaShown = 0;
                if (MediaGrid != null)
                {
                    MediaGrid.Visibility = Visibility.Collapsed;
                    foreach (var tile in _tiles) tile.Clear();
                }
                return;
            }

            if (MediaGrid == null) FindName("MediaGrid");

            _mediaShown = Math.Min(_gridIndexes.Count, AppConstants.SocialMediaGridLimit);
            EnsureTiles(_mediaShown);
            for (var i = 0; i < _tiles.Count; i++)
            {
                var tile = _tiles[i];
                if (i >= _mediaShown)
                {
                    tile.Clear();
                    tile.Button.Visibility = Visibility.Collapsed;
                    continue;
                }

                var fileIndex = _gridIndexes[i];
                tile.Show(files[fileIndex], fileIndex, i, _mediaShown, _gridIndexes.Count, item.IsMediaRevealed);
            }

            LayoutTiles(_mediaShown);

            var first = files[_gridIndexes[0]];
            _singleAspect = first.Width.HasValue && first.Height.HasValue
                            ? (double)first.Height.Value / first.Width.Value
                            : 9.0 / 16.0;

            MediaGrid.Visibility = Visibility.Visible;
            UpdateMediaHeight(MediaGrid.ActualWidth);
        }

        private void RenderAudio(SocialNoteItem item, IReadOnlyList<SocialDriveFile> files)
        {
            if (_audioIndexes.Count == 0)
            {
                ClearAudio();
                return;
            }

            if (AudioPanel == null) FindName("AudioPanel");

            while (_bars.Count < _audioIndexes.Count)
            {
                var added = new SocialAudioBar();
                added.RevealRequested += AudioBar_RevealRequested;
                AudioPanel.Children.Add(added);
                _bars.Add(added);
            }

            for (var i = 0; i < _bars.Count; i++)
            {
                var bar = _bars[i];
                if (i >= _audioIndexes.Count)
                {
                    bar.Clear();
                    bar.Visibility = Visibility.Collapsed;
                    continue;
                }

                var file = files[_audioIndexes[i]];
                bar.Margin = new Thickness(0, i == 0 ? 0 : 4, 0, 0);
                bar.Show(file, file.IsSensitive && !item.IsMediaRevealed);
                bar.Visibility = Visibility.Visible;
            }

            AudioPanel.Visibility = Visibility.Visible;
        }

        private void ClearAudio()
        {
            if (AudioPanel == null) return;

            AudioPanel.Visibility = Visibility.Collapsed;
            foreach (var bar in _bars) bar.Clear();
        }

        private void AudioBar_RevealRequested(object sender, EventArgs e)
        {
            var item = Item;
            if (item != null) item.IsMediaRevealed = true;
        }

        private void EnsureTiles(int count)
        {
            while (_tiles.Count < count)
            {
                var tile = new MediaTile(MediaGrid, TilePlate);
                tile.Button.Click += MediaTile_Click;
                _tiles.Add(tile);
            }
        }

        private void StopVideos()
        {
            foreach (var tile in _tiles)
            {
                tile.StopVideo();
            }
        }

        internal UIElement MediaAnchorFor(SocialNoteItem item, int fileIndex)
        {
            if (!_isLoaded || item == null || !ReferenceEquals(item, Item)) return null;

            var slot = _gridIndexes.IndexOf(fileIndex);
            if (slot < 0 || slot >= _mediaShown || slot >= _tiles.Count) return null;

            return _tiles[slot].AnchorFor(fileIndex);
        }

        internal ImageSource MediaPlaceholderFor(SocialNoteItem item, int fileIndex)
        {
            if (item == null || !ReferenceEquals(item, Item)) return null;

            var slot = _gridIndexes.IndexOf(fileIndex);
            if (slot < 0 || slot >= _mediaShown || slot >= _tiles.Count) return null;

            return _tiles[slot].ThumbnailFor(fileIndex);
        }

        private Binding TilePlate()
        {
            return new Binding { Source = TilePlateSource, Path = new PropertyPath("Background") };
        }

        private void LayoutTiles(int shown)
        {
            for (var i = 0; i < shown; i++)
            {
                var button = _tiles[i].Button;
                int row = 0, column = 0, rowSpan = 1, columnSpan = 1;

                switch (shown)
                {
                    case 1:
                        rowSpan = 2;
                        columnSpan = 2;
                        break;
                    case 2:
                        column = i;
                        rowSpan = 2;
                        break;
                    case 3:
                        if (i == 0) { row = 0; column = 0; }
                        else if (i == 1) { row = 0; column = 1; rowSpan = 2; }
                        else { row = 1; column = 0; }
                        break;
                    default:
                        row = i / 2;
                        column = i % 2;
                        break;
                }

                Place(button, row, column, rowSpan, columnSpan);
                if (_tiles[i].PlayerHost != null) Place(_tiles[i].PlayerHost, row, column, rowSpan, columnSpan);
            }
        }

        private static void Place(FrameworkElement element, int row, int column, int rowSpan, int columnSpan)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            Grid.SetRowSpan(element, rowSpan);
            Grid.SetColumnSpan(element, columnSpan);
        }

        private void MediaGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            try
            {
                UpdateMediaHeight(e.NewSize.Width);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: media layout failed", ex);
            }
        }

        private void UpdateMediaHeight(double width)
        {
            if (MediaGrid == null || width <= 0 || _mediaShown == 0) return;

            double height;
            if (_mediaShown == 1)
            {
                height = width * _singleAspect;
                height = Math.Max(width / 2, Math.Min(height, Math.Min(width * 1.25, MaximumSingleHeight)));
            }
            else
            {
                height = width * 9.0 / 16.0;
            }

            height = Math.Round(height);
            if (double.IsNaN(MediaGrid.Height) || Math.Abs(MediaGrid.Height - height) >= 1)
            {
                MediaGrid.Height = height;
            }
        }

        private async void MediaTile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                var button = sender as Control;
                if (item == null || button == null || !(button.Tag is int)) return;

                var index = (int)button.Tag;
                if (index < 0 || index >= item.Media.Count) return;

                var file = item.Media[index];
                if (file.IsSensitive && !item.IsMediaRevealed)
                {
                    item.IsMediaRevealed = true;
                    return;
                }

                switch (file.Kind)
                {
                    case SocialDriveFileKind.Image:
                    case SocialDriveFileKind.Gif:
                        SocialMediaLightbox.Show(this, item, index, button.FocusState);
                        break;
                    case SocialDriveFileKind.Video:
                        var slot = _gridIndexes.IndexOf(index);
                        if (slot >= 0 && slot < _mediaShown && slot < _tiles.Count) _tiles[slot].PlayVideo(file, button.FocusState);
                        break;
                    default:
                        await WebLauncher.LaunchAsync(file.Url);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the attachment", ex);
            }
        }

        private void RenderLinkCard(SocialNoteItem item)
        {
            var preview = item.IsHidden || item.IsMuted ? null : item.LinkPreview;
            _drawnPreview = preview;
            _drawnPreviewHold = item.LinkPreviewHold;
            RenderLinkOffer(item, preview == null);
            if (preview == null)
            {
                if (LinkCardButton != null) LinkCardButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (LinkCardButton == null) FindName("LinkCardButton");

            var site = string.IsNullOrWhiteSpace(preview.SiteName) ? HostOf(preview.Url) : preview.SiteName;

            LinkTitleText.Text = preview.Title;
            LinkDescriptionText.Text = preview.Description ?? "";
            LinkDescriptionText.Visibility = string.IsNullOrWhiteSpace(preview.Description) ? Visibility.Collapsed : Visibility.Visible;
            LinkSiteText.Text = site ?? "";

            var thumbnail = preview.IsSensitive ? null : WebLauncher.TryCreateFetchUri(DataSaverService.PictureUrl(preview.ThumbnailUrl));
            if (thumbnail != null)
            {
                LinkThumbImage.Source = RemoteImage.Load(thumbnail, width: LinkThumbnailSize);
                LinkThumbHost.Visibility = Visibility.Visible;
            }
            else
            {
                LinkThumbImage.Source = null;
                LinkThumbHost.Visibility = Visibility.Collapsed;
            }

            AutomationProperties.SetName(LinkCardButton, LocalizedStrings.Format("SocialLinkCardAutomationFormat", preview.Title, site ?? ""));
            ToolTipService.SetToolTip(LinkCardButton, preview.Url);
            LinkCardButton.Visibility = Visibility.Visible;
        }

        private void RenderLinkOffer(SocialNoteItem item, bool isPreviewMissing)
        {
            var hold = item.LinkPreviewHold;
            if (!isPreviewMissing || hold == SocialLinkPreviewHold.None || item.IsHidden || item.IsMuted)
            {
                if (LinkOfferButton != null) LinkOfferButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (LinkOfferButton == null) FindName("LinkOfferButton");

            var text = LocalizedStrings.Get(hold == SocialLinkPreviewHold.Offered ? "SocialLinkPreviewOffer"
                                            : hold == SocialLinkPreviewHold.Loading ? "SocialLinkPreviewLoading"
                                            : "SocialLinkPreviewMissing");
            LinkOfferText.Text = text;
            AutomationProperties.SetName(LinkOfferButton,
                                         LocalizedStrings.Format("SocialLinkPreviewOfferAutomationFormat", text, HostOf(item.LinkPreviewUrl) ?? ""));
            ToolTipService.SetToolTip(LinkOfferButton, item.LinkPreviewUrl);
            LinkOfferButton.Visibility = Visibility.Visible;
        }

        private void LinkOfferButton_Click(object sender, RoutedEventArgs e)
        {
            var item = Item;
            if (item != null) item.ReleaseLinkPreview();
        }

        private static string HostOf(string url)
        {
            var uri = WebLauncher.TryCreateWebUri(url);
            return uri == null ? null : uri.Host;
        }

        private void RenderQuote(SocialNoteItem item)
        {
            var quote = item.Quote;
            if (quote == null)
            {
                if (QuoteButton != null) QuoteButton.Visibility = Visibility.Collapsed;
                return;
            }

            if (QuoteButton == null) FindName("QuoteButton");

            var name = SocialNoteItem.DisplayNameOf(quote.User);
            QuoteAvatar.DisplayName = name;
            QuoteAvatar.ProfilePicture = SmallAvatar(quote.User);

            MfmInlineBuilder.Fill(QuoteNameText, item.QuoteNameSegments, false, MfmInlineBuilder.NameEmojiSize);
            QuoteTimeText.Text = item.QuoteTimeText ?? "";

            MfmInlineBuilder.Fill(QuoteBodyText, item.QuoteBodySegments, false, MfmInlineBuilder.BodyEmojiSize);
            QuoteBodyText.Visibility = item.QuoteBodySegments != null && item.QuoteBodySegments.Count > 0
                                       ? Visibility.Visible
                                       : Visibility.Collapsed;

            var attachments = quote.Files.Count;
            QuoteAttachmentsText.Text = attachments == 1
                                        ? LocalizedStrings.Get("SocialQuoteAttachmentsOne")
                                        : LocalizedStrings.Format("SocialQuoteAttachmentsFormat", attachments);
            QuoteAttachmentsText.Visibility = attachments > 0 ? Visibility.Visible : Visibility.Collapsed;

            AutomationProperties.SetName(QuoteButton,
                                         LocalizedStrings.Format("SocialQuoteAutomationFormat",
                                                                 quote.User == null ? name : quote.User.Handle,
                                                                 MfmText.PlainText(item.QuoteBodySegments)));
            QuoteButton.Visibility = Visibility.Visible;
        }

        private static ImageSource SmallAvatar(SocialUser user)
        {
            var uri = user == null ? null : WebLauncher.TryCreateFetchUri(user.AvatarUrl);
            if (uri == null) return null;

            return RemoteImage.Load(uri, (int)QuoteAvatarSize, (int)QuoteAvatarSize);
        }

        private async void AvatarButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                if (item != null) await SocialWindows.ShowUserAsync(item.Author);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the author's profile", ex);
            }
        }

        private async void RenoterButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                if (item != null && item.Renoter != null) await SocialWindows.ShowUserAsync(item.Renoter);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the renoter's profile", ex);
            }
        }

        private async void ReplyToButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                if (item != null && item.ReplyToUser != null) await SocialWindows.ShowUserAsync(item.ReplyToUser);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the replied-to profile", ex);
            }
        }

        private void ContentWarningButton_Click(object sender, RoutedEventArgs e)
        {
            var item = Item;
            if (item != null) item.IsContentRevealed = !item.IsContentRevealed;
        }

        private async void LinkCardButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                var preview = item == null ? null : item.LinkPreview;
                if (preview != null) await WebLauncher.LaunchAsync(preview.Url);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the link", ex);
            }
        }

        private async void QuoteButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                if (item == null || item.Quote == null) return;

                if (!SocialThreads.Open(this, item.Quote, item.Quote.Id, false, SocialThreadTab.Replies))
                {
                    await WebLauncher.LaunchAsync(SocialLinks.NoteUrl(item.Quote.Id));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the quoted note", ex);
            }
        }

        private void ContinueThreadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = Item;
                if (item != null) SocialThreads.Open(this, item.Note, item.Note.Id, false, SocialThreadTab.Replies);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not continue the thread", ex);
            }
        }

        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var flyout = SocialMenus.Build(Item, MoreButton);
                SocialMenus.ShowAt(flyout, MoreButton, null);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteView: could not open the note menu", ex);
            }
        }

        private sealed class MediaTile
        {
            private const int FileLabelLayer = 1;

            private const int GifBadgeLayer = 2;

            private const int PlayLayer = 3;

            private const int SensitiveLayer = 4;

            private const int MoreLayer = 5;

            private readonly Grid _grid;

            private readonly Func<Binding> _plate;

            private readonly Grid _root;

            private readonly Image _placeholder;

            private readonly Image _thumbnail;

            private Grid _sensitive;

            private Border _gifBadge;

            private Grid _play;

            private StackPanel _fileLabel;

            private TextBlock _fileName;

            private Border _more;

            private TextBlock _moreText;

            private SocialInlineVideo _video;

            public MediaTile(Grid grid, Func<Binding> plate)
            {
                _grid = grid;
                _plate = plate;

                _root = new Grid();
                BindingOperations.SetBinding(_root, Panel.BackgroundProperty, plate());

                _placeholder = new Image { Stretch = Stretch.UniformToFill };
                _thumbnail = new Image { Stretch = Stretch.UniformToFill };
                _root.Children.Add(_placeholder);
                _root.Children.Add(_thumbnail);

                Button = new Button
                {
                    Style = StyleOf("SocialBareButtonStyle"),
                    Margin = new Thickness(2),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Content = _root,
                    Visibility = Visibility.Collapsed
                };
                grid.Children.Add(Button);
            }

            public Button Button { get; private set; }

            public Grid PlayerHost { get; private set; }

            private SocialDriveFile PlayingFile
            {
                get { return _video == null ? null : _video.File; }
            }

            private void AddLayer(FrameworkElement element, int layer)
            {
                Canvas.SetZIndex(element, layer);
                _root.Children.Add(element);
            }

            private static void ShowLayer(UIElement layer, bool visible)
            {
                if (layer != null) layer.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            }

            private void BuildFileLabel()
            {
                _fileName = new TextBlock
                {
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                _fileName.Style = StyleOf("CaptionTextBlockStyle");
                _fileLabel = new StackPanel
                {
                    Margin = new Thickness(8),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                PanelGap.SetItems(_fileLabel, 6);
                _fileLabel.Children.Add(new FontIcon { Glyph = "\uE723", FontSize = 24, IsTextScaleFactorEnabled = false });
                _fileLabel.Children.Add(_fileName);
                AddLayer(_fileLabel, FileLabelLayer);
            }

            private void BuildGifBadge()
            {
                _gifBadge = new Border
                {
                    Background = new SolidColorBrush(ScrimColor),
                    Padding = new Thickness(6, 1, 6, 2),
                    Margin = new Thickness(6),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Child = WhiteText(LocalizedStrings.Get("SocialMediaGifBadge"), "CaptionTextBlockStyle")
                };
                AddLayer(_gifBadge, GifBadgeLayer);
            }

            private void BuildPlay()
            {
                _play = new Grid
                {
                    Width = 44,
                    Height = 44,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                _play.Children.Add(new Windows.UI.Xaml.Shapes.Ellipse { Fill = new SolidColorBrush(ScrimColor) });
                _play.Children.Add(new FontIcon
                {
                    Glyph = "\uE768",
                    FontSize = 18,
                    Foreground = new SolidColorBrush(Colors.White),
                    IsTextScaleFactorEnabled = false
                });
                AddLayer(_play, PlayLayer);
            }

            private void BuildSensitive()
            {
                _sensitive = new Grid { Background = new SolidColorBrush(ScrimColor) };
                var sensitiveLabel = new StackPanel
                {
                    Margin = new Thickness(8),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                PanelGap.SetItems(sensitiveLabel, 2);
                sensitiveLabel.Children.Add(new FontIcon
                {
                    Glyph = "\uE7B3",
                    FontSize = 20,
                    Foreground = new SolidColorBrush(Colors.White),
                    IsTextScaleFactorEnabled = false,
                    Margin = new Thickness(0, 0, 0, 4)
                });
                sensitiveLabel.Children.Add(WhiteText(LocalizedStrings.Get("SocialSensitiveMedia"), "BaseTextBlockStyle"));
                sensitiveLabel.Children.Add(WhiteText(LocalizedStrings.Get("SocialSensitiveMediaHint"), "CaptionTextBlockStyle"));
                _sensitive.Children.Add(sensitiveLabel);
                AddLayer(_sensitive, SensitiveLayer);
            }

            private void BuildMore()
            {
                _moreText = WhiteText("", "SubtitleTextBlockStyle");
                _moreText.HorizontalAlignment = HorizontalAlignment.Center;
                _moreText.VerticalAlignment = VerticalAlignment.Center;
                _more = new Border
                {
                    Background = new SolidColorBrush(ScrimColor),
                    Child = _moreText
                };
                AddLayer(_more, MoreLayer);
            }

            private void BuildPlayer()
            {
                PlayerHost = new Grid
                {
                    Margin = new Thickness(2),
                    Visibility = Visibility.Collapsed
                };
                BindingOperations.SetBinding(PlayerHost, Panel.BackgroundProperty, _plate());
                Place(PlayerHost, Grid.GetRow(Button), Grid.GetColumn(Button), Grid.GetRowSpan(Button), Grid.GetColumnSpan(Button));
                _grid.Children.Add(PlayerHost);

                _video = new SocialInlineVideo(PlayerHost, Button);
            }

            public UIElement AnchorFor(int index)
            {
                if (!(Button.Tag is int) || (int)Button.Tag != index || !Button.IsShown()) return null;
                if (_sensitive != null && _sensitive.IsShown()) return null;

                if (_thumbnail.Source != null) return _thumbnail;
                return _placeholder.Source != null ? _placeholder : null;
            }

            public ImageSource ThumbnailFor(int index)
            {
                if (!(Button.Tag is int) || (int)Button.Tag != index) return null;

                return _thumbnail.Source;
            }

            public void PlayVideo(SocialDriveFile file, FocusState focusState)
            {
                if (_video == null) BuildPlayer();

                var poster = _thumbnail.Source ?? BlurhashImage.CachedBitmap(file.Blurhash, BlurhashSize, VideoPosterBlurhashHeight);
                _video.Play(file, poster, focusState);
            }

            public void StopVideo()
            {
                if (_video != null) _video.Stop();
            }

            public void Clear()
            {
                StopVideo();
                _placeholder.Source = null;
                _thumbnail.Source = null;
                Button.Tag = null;
            }

            public void Show(SocialDriveFile file, int fileIndex, int slot, int shown, int total, bool revealed)
            {
                if (!ReferenceEquals(PlayingFile, file)) StopVideo();

                Button.Tag = fileIndex;

                var hidden = file.IsSensitive && !revealed;
                var visual = file.IsVisual;

                _placeholder.Source = visual ? BlurhashImage.CachedBitmap(file.Blurhash, BlurhashSize, BlurhashSize) : null;
                _thumbnail.Source = hidden || !visual ? null : Thumbnail(file, DecodeWidth(file, slot, shown));

                if (hidden && _sensitive == null) BuildSensitive();
                ShowLayer(_sensitive, hidden);

                var isGif = !hidden && file.Kind == SocialDriveFileKind.Gif;
                if (isGif && _gifBadge == null) BuildGifBadge();
                ShowLayer(_gifBadge, isGif);

                var isVideo = !hidden && file.Kind == SocialDriveFileKind.Video;
                if (isVideo && _play == null) BuildPlay();
                ShowLayer(_play, isVideo);

                if (!visual && _fileLabel == null) BuildFileLabel();
                if (!visual) _fileName.Text = file.Name ?? "";
                ShowLayer(_fileLabel, !visual);

                var extra = total - shown;
                var showsMore = slot == shown - 1 && extra > 0 && !hidden;
                if (showsMore && _more == null) BuildMore();
                if (showsMore) _moreText.Text = LocalizedStrings.Format("SocialMediaMoreFormat", extra);
                ShowLayer(_more, showsMore);

                var kind = LocalizedStrings.Get(KindKey(file.Kind));
                string name;
                if (hidden)
                {
                    name = LocalizedStrings.Format("SocialMediaSensitiveAutomationFormat", kind);
                }
                else if (!string.IsNullOrWhiteSpace(file.Comment))
                {
                    name = LocalizedStrings.Format("SocialMediaTileAltAutomationFormat", kind, slot + 1, total, file.Comment);
                }
                else
                {
                    name = LocalizedStrings.Format("SocialMediaTileAutomationFormat", kind, slot + 1, total);
                }

                AutomationProperties.SetName(Button, name);
                ToolTipService.SetToolTip(Button, hidden || string.IsNullOrWhiteSpace(file.Comment) ? null : file.Comment);
                if (PlayingFile == null) Button.Visibility = Visibility.Visible;
            }

            private static double DecodeWidth(SocialDriveFile file, int slot, int shown)
            {
                if (shown == 1) return SingleDecodeWidth;

                var tall = shown == 2 || (shown == 3 && slot == 1);
                return DecodeSize.CoverWidth(TileWidth, tall ? TallTileHeight : ShortTileHeight, file.Width, file.Height, GridDecodeWidth);
            }

            private static ImageSource Thumbnail(SocialDriveFile file, double decodeWidth)
            {
                var isThumbnail = !string.IsNullOrEmpty(file.ThumbnailUrl);
                if (!isThumbnail && file.Kind != SocialDriveFileKind.Image && file.Kind != SocialDriveFileKind.Gif) return null;

                var uri = WebLauncher.TryCreateFetchUri(isThumbnail ? file.ThumbnailUrl : file.Url);
                return uri == null ? null : RemoteImage.LoadFile(uri, file, isThumbnail, decodeWidth);
            }

            private static string KindKey(SocialDriveFileKind kind)
            {
                switch (kind)
                {
                    case SocialDriveFileKind.Image: return "SocialMediaImageAutomation";
                    case SocialDriveFileKind.Gif: return "SocialMediaGifAutomation";
                    case SocialDriveFileKind.Video: return "SocialMediaVideoAutomation";
                    default: return "SocialMediaFileAutomation";
                }
            }

            private static TextBlock WhiteText(string text, string styleKey)
            {
                var block = new TextBlock
                {
                    Text = text,
                    Foreground = new SolidColorBrush(Colors.White),
                    TextWrapping = TextWrapping.NoWrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                block.Style = StyleOf(styleKey);
                return block;
            }
        }
    }
}
