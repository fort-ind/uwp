using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Fort.ind_UWP
{
    internal sealed class SocialReactionChip
    {
        private const double ImageSize = 18;

        private const double EmojiFontSize = 16;

        private const double NameMaxWidth = 120;

        [ThreadStatic]
        private static FontFamily t_emojiFont;

        private static FontFamily EmojiFont
        {
            get { return t_emojiFont ?? (t_emojiFont = new FontFamily("Segoe UI Emoji")); }
        }

        private readonly TextBlock _emojiText;

        private readonly Image _emojiImage;

        private readonly TextBlock _countText;

        private Uri _imageUri;

        private bool _imageFailed;

        private string _name;

        public SocialReactionChip()
        {
            _emojiText = new TextBlock
            {
                FontFamily = EmojiFont,
                FontSize = EmojiFontSize,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = NameMaxWidth,
                IsTextScaleFactorEnabled = false
            };

            _emojiImage = new Image
            {
                Width = ImageSize,
                Height = ImageSize,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };

            _countText = new TextBlock
            {
                Style = SocialNoteView.StyleOf("CaptionTextBlockStyle"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };

            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(_emojiText);
            content.Children.Add(_emojiImage);
            content.Children.Add(_countText);

            Button = new ToggleButton
            {
                Style = SocialNoteView.StyleOf("SocialReactionChipStyle"),
                Content = content,
                IsHitTestVisible = false,
                IsTabStop = false
            };
        }

        public ToggleButton Button { get; private set; }

        public string Key { get; private set; }

        public void Show(SocialNoteItem item, SocialReactionCount reaction)
        {
            Show(reaction, item.ReactionImageUri(reaction.Key), SocialReactions.AreSame(reaction.Key, item.MyReaction));
        }

        public void Show(SocialReactionCount reaction, Uri uri, bool mine)
        {
            Key = reaction.Key;

            if (uri == null)
            {
                _imageUri = null;
                _imageFailed = false;
                _emojiImage.Source = null;
                ShowText(reaction.Key);
            }
            else if (Equals(uri, _imageUri) && _imageFailed)
            {
                ShowText(reaction.Key);
            }
            else
            {
                if (!Equals(uri, _imageUri))
                {
                    _imageUri = uri;
                    _imageFailed = false;
                    var bitmap = RemoteImage.Load(uri, height: (int)ImageSize);
                    bitmap.ImageFailed += Bitmap_ImageFailed;
                    _emojiImage.Source = bitmap;
                }

                _emojiImage.Visibility = Visibility.Visible;
                _emojiText.Visibility = Visibility.Collapsed;
            }

            _countText.Text = CountText.Format(reaction.Count);
            _name = SocialReactions.SpokenName(reaction.Key);

            var spoken = LocalizedStrings.Format(mine ? "SocialReactionChipMineAutomationFormat" : "SocialReactionChipAutomationFormat",
                                                 _name, CountText.Format(reaction.Count));
            AutomationProperties.SetName(Button, spoken);
            ToolTipService.SetToolTip(Button, SocialReactions.IsRemoteCustom(reaction.Key)
                                              ? LocalizedStrings.Format("SocialReactionChipRemoteTooltipFormat", _name)
                                              : _name);
            Button.Visibility = Visibility.Visible;
        }

        private void ShowText(string key)
        {
            var custom = SocialReactions.IsCustom(key);
            _emojiImage.Visibility = Visibility.Collapsed;
            if (custom) _emojiText.ClearValue(TextBlock.FontFamilyProperty);
            else _emojiText.FontFamily = EmojiFont;
            _emojiText.FontSize = custom ? _countText.FontSize : EmojiFontSize;
            _emojiText.Text = SocialReactions.SpokenName(key);
            _emojiText.Visibility = Visibility.Visible;
        }

        private void Bitmap_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            var bitmap = sender as BitmapImage;
            if (bitmap == null) return;

            bitmap.ImageFailed -= Bitmap_ImageFailed;
            if (!ReferenceEquals(bitmap, _emojiImage.Source) || Key == null) return;

            _imageFailed = true;
            _emojiImage.Source = null;
            ShowText(Key);
        }

        public void SetAccessible(bool accessible)
        {
            AutomationProperties.SetAccessibilityView(Button, accessible ? AccessibilityView.Content : AccessibilityView.Raw);
        }

        public void Hide()
        {
            Key = null;
            Button.Visibility = Visibility.Collapsed;
        }
    }
}
