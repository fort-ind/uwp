using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Windows.Globalization.DateTimeFormatting;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed partial class SocialProfileDetails : UserControl
    {
        private const int RoleIconSize = 16;

        private const double VerifiedTickSize = 14;

        private readonly AccessibilitySettings _accessibilitySettings = new AccessibilitySettings();

        private readonly List<Border> _roleTags = new List<Border>();

        private SocialUserDetail _detail;

        private bool _tagsHighContrast;

        private string _achievementsUserId;

        private int _achievementsVersion;

        private IReadOnlyList<SocialAchievement> _achievements;

        private readonly EventHookups _handlers = new EventHookups();

        public SocialProfileDetails()
        {
            this.InitializeComponent();

            _handlers.Add(() => _accessibilitySettings.HighContrastChanged += AccessibilitySettings_HighContrastChanged,
                          () => _accessibilitySettings.HighContrastChanged -= AccessibilitySettings_HighContrastChanged);
        }

        public event EventHandler<SocialFollowList> FollowListRequested;

        public bool ShowAccountAge { get; set; }

        public bool HasContent
        {
            get
            {
                return TagsPanel.IsShown()
                       || MemoPanel.IsShown()
                       || BioText.IsShown()
                       || FieldsGrid.IsShown()
                       || InfoPanel.IsShown()
                       || CountsText.IsShown();
            }
        }

        public void Paint(SocialUserDetail detail, IReadOnlyDictionary<string, Uri> instanceEmojis)
        {
            if (detail == null) return;

            _detail = detail;
            var user = detail.User;
            var localEmojis = IsLocal(user) ? instanceEmojis : null;

            PaintTags(detail);
            PaintMemo(detail);

            var bio = MfmText.Parse(detail.Description, user.Emojis, localEmojis, null);
            if (bio.Count > 0)
            {
                MfmInlineBuilder.Fill(BioText, bio, true, MfmInlineBuilder.BodyEmojiSize);
                BioText.Visibility = Visibility.Visible;
            }
            else
            {
                BioText.Visibility = Visibility.Collapsed;
            }

            PaintFields(detail, localEmojis);
            PaintAchievements(detail);
            PaintInfo(detail);
            PaintCounts(detail);
        }

        public void PaintRelation(SocialUserDetail detail)
        {
            if (detail == null) return;

            _detail = detail;
            PaintRelationTags(detail);
            PaintMemo(detail);
            PaintCounts(detail);
        }

        private void PaintMemo(SocialUserDetail detail)
        {
            var memo = detail.Memo == null ? null : detail.Memo.Trim();
            MemoText.Text = memo ?? "";
            MemoPanel.Visibility = string.IsNullOrEmpty(memo) ? Visibility.Collapsed : Visibility.Visible;
        }

        public void Clear()
        {
            _detail = null;
            foreach (var tag in _roleTags)
            {
                TagsPanel.Children.Remove(tag);
            }
            _roleTags.Clear();

            TagsPanel.Visibility = Visibility.Collapsed;
            MemoText.Text = "";
            MemoPanel.Visibility = Visibility.Collapsed;
            BioText.Blocks.Clear();
            BioText.Visibility = Visibility.Collapsed;
            ClearFields();
            FieldsGrid.Visibility = Visibility.Collapsed;
            InfoPanel.Visibility = Visibility.Collapsed;
            _achievementsVersion++;
            _achievementsUserId = null;
            _achievements = null;
            AchievementsButton.Visibility = Visibility.Collapsed;
            CountsText.Inlines.Clear();
            CountsText.Visibility = Visibility.Collapsed;
        }

        private static bool IsLocal(SocialUser user)
        {
            return user != null && string.IsNullOrWhiteSpace(user.Host);
        }

        private void Details_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _handlers.Attach();

                RepaintTagsIfContrastChanged();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileDetails: could not watch high contrast", ex);
            }
        }

        private void Details_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();
        }

        private void AccessibilitySettings_HighContrastChanged(AccessibilitySettings sender, object args)
        {
            Dispatcher.RunGuarded("SocialProfileDetails: could not repaint the role tags", RepaintTagsIfContrastChanged);
        }

        private void RepaintTagsIfContrastChanged()
        {
            if (_detail != null && _tagsHighContrast != _accessibilitySettings.HighContrast) PaintTags(_detail);
        }

        private void PaintTags(SocialUserDetail detail)
        {
            foreach (var tag in _roleTags)
            {
                TagsPanel.Children.Remove(tag);
            }
            _roleTags.Clear();
            _tagsHighContrast = _accessibilitySettings.HighContrast;

            var index = 0;
            foreach (var tag in detail.Roles.Select(BuildRoleTag))
            {
                TagsPanel.Children.Insert(index++, tag);
                _roleTags.Add(tag);
            }

            BotTag.Visibility = detail.User.IsBot ? Visibility.Visible : Visibility.Collapsed;
            LockedTag.Visibility = detail.IsLocked ? Visibility.Visible : Visibility.Collapsed;
            PaintRelationTags(detail);
        }

        private void PaintRelationTags(SocialUserDetail detail)
        {
            FollowsYouTag.Visibility = detail.IsFollowed ? Visibility.Visible : Visibility.Collapsed;
            TagsPanel.Visibility = _roleTags.Count > 0 || detail.IsFollowed || detail.User.IsBot || detail.IsLocked
                                   ? Visibility.Visible
                                   : Visibility.Collapsed;
        }

        private Border BuildRoleTag(SocialRole role)
        {
            var tag = new Border { Style = LocalStyle("ProfileRoleTagStyle") };

            Windows.UI.Color color;
            if (!_tagsHighContrast && ColorHelper.TryHexToColor(role.Color, out color))
            {
                tag.BorderBrush = new SolidColorBrush(color);
            }

            var content = new StackPanel { Orientation = Orientation.Horizontal };
            PanelGap.SetItems(content, 4);

            var iconUri = WebLauncher.TryCreateFetchUri(role.IconUrl);
            if (iconUri != null)
            {
                var bitmap = RemoteImage.Load(iconUri, height: RoleIconSize);

                var icon = new Image
                {
                    Source = bitmap,
                    Height = RoleIconSize,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                };
                AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
                icon.ImageFailed += RoleIcon_ImageFailed;
                content.Children.Add(icon);
            }

            content.Children.Add(new TextBlock
            {
                Text = role.Name ?? "",
                Style = CaptionStyle(),
                VerticalAlignment = VerticalAlignment.Center
            });

            tag.Child = content;

            if (!string.IsNullOrWhiteSpace(role.Description))
            {
                ToolTipService.SetToolTip(tag, role.Description.Trim());
            }

            return tag;
        }

        private Style CaptionStyle()
        {
            var text = FollowsYouTag.Child as TextBlock;
            return text == null ? null : text.Style;
        }

        private static void RoleIcon_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            var icon = sender as Image;
            if (icon != null) icon.Visibility = Visibility.Collapsed;
        }

        private void ClearFields()
        {
            for (var index = FieldsGrid.Children.Count - 1; index >= 0; index--)
            {
                if (FieldsGrid.Children[index] != VerifiedBrushSource) FieldsGrid.Children.RemoveAt(index);
            }

            FieldsGrid.RowDefinitions.Clear();
        }

        private void PaintFields(SocialUserDetail detail, IReadOnlyDictionary<string, Uri> localEmojis)
        {
            ClearFields();

            var row = 0;
            foreach (var field in detail.Fields)
            {
                FieldsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var label = new TextBlock
                {
                    Text = MfmText.PlainName(field.Name),
                    Style = LocalStyle("ProfileFieldLabelStyle"),
                    TextWrapping = TextWrapping.Wrap
                };
                BindingOperations.SetBinding(label, TextBlock.ForegroundProperty,
                                             new Binding { Source = LocationText, Path = new PropertyPath("Foreground") });
                Grid.SetRow(label, row);
                FieldsGrid.Children.Add(label);

                var value = new RichTextBlock
                {
                    Style = BioText.Style,
                    IsTextSelectionEnabled = false,
                    TextWrapping = TextWrapping.Wrap
                };
                MfmInlineBuilder.Fill(value, MfmText.Parse(field.Value, detail.User.Emojis, localEmojis, null), true, MfmInlineBuilder.BodyEmojiSize);
                Grid.SetRow(value, row);
                Grid.SetColumn(value, 1);
                FieldsGrid.Children.Add(value);

                if (field.IsVerified) AppendVerifiedTick(value);

                row++;
            }

            FieldsGrid.Visibility = row > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AppendVerifiedTick(RichTextBlock value)
        {
            var paragraph = value.Blocks.OfType<Paragraph>().LastOrDefault();
            if (paragraph == null)
            {
                paragraph = new Paragraph();
                value.Blocks.Add(paragraph);
            }

            var label = LocalizedStrings.Get("SocialProfileVerifiedLink");
            var tick = new FontIcon
            {
                Glyph = "\uE930",
                FontSize = VerifiedTickSize,
                Margin = new Thickness(6, 0, 0, -Math.Round(VerifiedTickSize * 0.2)),
                IsTextScaleFactorEnabled = false
            };
            BindingOperations.SetBinding(tick, IconElement.ForegroundProperty,
                                         new Binding { Source = VerifiedBrushSource, Path = new PropertyPath("Background") });
            AutomationProperties.SetName(tick, label);
            ToolTipService.SetToolTip(tick, label);
            paragraph.Inlines.Add(new InlineUIContainer { Child = tick });
        }

        private Style LocalStyle(string key)
        {
            object value;
            return Resources.TryGetValue(key, out value) ? value as Style : null;
        }

        private void PaintInfo(SocialUserDetail detail)
        {
            SetInfoLine(LocationLine, LocationText, string.IsNullOrWhiteSpace(detail.Location) ? null : detail.Location.Trim());
            SetInfoLine(BirthdayLine, BirthdayText, FormatBirthday(detail.Birthday));
            SetInfoLine(JoinedLine, JoinedText, FormatJoined(detail.CreatedAt));

            UpdateInfoPanel();
        }

        private void UpdateInfoPanel()
        {
            InfoPanel.Visibility = LocationLine.IsShown()
                                   || BirthdayLine.IsShown()
                                   || JoinedLine.IsShown()
                                   || AchievementsButton.IsShown()
                                   ? Visibility.Visible
                                   : Visibility.Collapsed;
        }

        private void PaintAchievements(SocialUserDetail detail)
        {
            var user = detail.User;
            if (string.Equals(_achievementsUserId, user.Id, StringComparison.Ordinal))
            {
                ShowAchievementsLine();
                return;
            }

            _achievementsUserId = user.Id;
            _achievements = null;
            _achievementsVersion++;
            ShowAchievementsLine();
            if (IsLocal(user)) LoadAchievements(user.Id, _achievementsVersion);
        }

        private async void LoadAchievements(string userId, int version)
        {
            try
            {
                var result = await SocialContentService.FetchUserAchievementsAsync(userId, CancellationToken.None);
                if (version != _achievementsVersion) return;

                if (result.Status != SocialApiStatus.Ok)
                {
                    AppLog.Warning($"SocialProfileDetails: achievements not loaded ({result.Status})");
                    return;
                }

                _achievements = result.Value;
                ShowAchievementsLine();
                UpdateInfoPanel();
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileDetails: could not load the achievements", ex);
            }
        }

        private void ShowAchievementsLine()
        {
            var count = _achievements == null ? 0 : _achievements.Count;
            AchievementsText.Text = count == 1
                                    ? LocalizedStrings.Get("SocialProfileAchievementsOne")
                                    : LocalizedStrings.Format("SocialProfileAchievementsFormat", count);
            AchievementsButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AchievementsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_achievements == null || _achievements.Count == 0) return;

                var name = _detail == null ? null : SocialNoteItem.DisplayNameOf(_detail.User);
                SocialAchievementList.ShowAt(AchievementsButton, _achievements, name, JoinedText);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileDetails: could not show the achievements", ex);
            }
        }

        private string FormatJoined(DateTimeOffset createdAt)
        {
            if (createdAt == DateTimeOffset.MinValue) return null;

            var date = RelativeTime.FormatDate(createdAt);
            if (!ShowAccountAge) return LocalizedStrings.Format("SocialProfileJoinedFormat", date);

            return LocalizedStrings.Format("ProfileJoinedWithAgeFormat", date, FormatAccountAge(createdAt, DateTimeOffset.Now));
        }

        private static string FormatAccountAge(DateTimeOffset createdAt, DateTimeOffset now)
        {
            var start = createdAt.ToLocalTime().Date;
            var today = now.ToLocalTime().Date;
            if (today < start) today = start;

            var months = (today.Year - start.Year) * 12 + today.Month - start.Month;
            if (today.Day < start.Day) months--;

            if (months >= 12)
            {
                var years = months / 12;
                return years == 1 ? LocalizedStrings.Get("ProfileAgeYearOne") : LocalizedStrings.Format("ProfileAgeYearsFormat", years);
            }

            if (months >= 1)
            {
                return months == 1 ? LocalizedStrings.Get("ProfileAgeMonthOne") : LocalizedStrings.Format("ProfileAgeMonthsFormat", months);
            }

            var days = Math.Max(1, (int)(today - start).TotalDays);
            return days == 1 ? LocalizedStrings.Get("ProfileAgeDayOne") : LocalizedStrings.Format("ProfileAgeDaysFormat", days);
        }

        private static void SetInfoLine(FrameworkElement line, TextBlock text, string value)
        {
            text.Text = value ?? "";
            line.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }

        private static string FormatBirthday(string birthday)
        {
            if (string.IsNullOrWhiteSpace(birthday)) return null;

            DateTimeOffset parsed;
            if (!DateTimeOffset.TryParseExact(birthday.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                              DateTimeStyles.AssumeUniversal, out parsed))
            {
                return null;
            }

            try
            {
                var formatter = new DateTimeFormatter("month day");
                return LocalizedStrings.Format("SocialProfileBirthdayFormat",
                                               formatter.Format(new DateTimeOffset(parsed.Year, parsed.Month, parsed.Day, 12, 0, 0, TimeSpan.Zero)));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialProfileDetails: could not format a birthday", ex);
                return null;
            }
        }

        private void PaintCounts(SocialUserDetail detail)
        {
            CountsText.Inlines.Clear();

            var viewer = SocialContentService.CurrentAccountId();
            var parts = 0;

            if (detail.NotesCount.HasValue)
            {
                CountText.AppendBold(CountsText.Inlines,
                                     detail.NotesCount.Value == 1 ? "SocialProfileNotesCountOneFormat" : "SocialProfileNotesCountFormat",
                                     detail.NotesCount.Value);
                parts++;
            }

            if (detail.ShowsFollowingCount(viewer))
            {
                AppendSeparator(parts);
                CountsText.Inlines.Add(CountLink("ProfileFollowingCountFormat", detail.FollowingCount.GetValueOrDefault(), SocialFollowList.Following));
                parts++;
            }

            if (detail.ShowsFollowersCount(viewer))
            {
                AppendSeparator(parts);
                var followers = detail.FollowersCount.GetValueOrDefault();
                CountsText.Inlines.Add(CountLink(followers == 1 ? "ProfileFollowersCountOneFormat" : "ProfileFollowersCountFormat",
                                                 followers,
                                                 SocialFollowList.Followers));
                parts++;
            }

            CountsText.Visibility = parts > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AppendSeparator(int partsSoFar)
        {
            if (partsSoFar > 0) CountsText.Inlines.Add(new Run { Text = LocalizedStrings.Get("SocialProfileCountSeparator") });
        }

        private Hyperlink CountLink(string formatKey, int count, SocialFollowList list)
        {
            var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None };
            CountText.AppendBold(link.Inlines, formatKey, count);

            if (list == SocialFollowList.Following)
            {
                link.Click += FollowingLink_Click;
            }
            else
            {
                link.Click += FollowersLink_Click;
            }

            return link;
        }

        private void FollowingLink_Click(Hyperlink sender, HyperlinkClickEventArgs args)
        {
            RequestFollowList(SocialFollowList.Following);
        }

        private void FollowersLink_Click(Hyperlink sender, HyperlinkClickEventArgs args)
        {
            RequestFollowList(SocialFollowList.Followers);
        }

        private void RequestFollowList(SocialFollowList list)
        {
            var handler = FollowListRequested;
            if (handler != null) handler(this, list);
        }
    }
}
