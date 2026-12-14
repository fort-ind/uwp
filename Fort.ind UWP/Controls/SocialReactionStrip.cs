using System;
using System.Collections.Generic;
using System.Globalization;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public sealed class SocialReactionStrip : UserControl
    {
        private const double ImageSize = 18;

        private const double EmojiFontSize = 16;

        public static readonly DependencyProperty ReactionsProperty =
            DependencyProperty.Register("Reactions", typeof(object), typeof(SocialReactionStrip), new PropertyMetadata(null, OnReactionsChanged));

        [ThreadStatic]
        private static FontFamily t_emojiFont;

        private readonly StackPanel _root = new StackPanel { Orientation = Orientation.Horizontal };

        public SocialReactionStrip()
        {
            IsTabStop = false;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
            Content = _root;
        }

        private static FontFamily EmojiFont
        {
            get { return t_emojiFont ?? (t_emojiFont = new FontFamily("Segoe UI Emoji")); }
        }

        public object Reactions
        {
            get { return GetValue(ReactionsProperty); }
            set { SetValue(ReactionsProperty, value); }
        }

        private static void OnReactionsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var strip = sender as SocialReactionStrip;
            if (strip == null) return;

            try
            {
                strip.Rebuild(e.NewValue as IReadOnlyList<SocialFeedReaction>);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialReactionStrip: could not draw the reactions", ex);
            }
        }

        private void Rebuild(IReadOnlyList<SocialFeedReaction> reactions)
        {
            _root.Children.Clear();
            if (reactions == null) return;

            foreach (var reaction in reactions)
            {
                var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 0) };
                if (reaction.ImageUri != null)
                {
                    item.Children.Add(new Image
                    {
                        Width = ImageSize,
                        Height = ImageSize,
                        Stretch = Stretch.Uniform,
                        VerticalAlignment = VerticalAlignment.Center,
                        Source = RemoteImage.Load(reaction.ImageUri, (int)ImageSize, (int)ImageSize)
                    });
                }
                else
                {
                    var text = new TextBlock
                    {
                        Text = reaction.Text,
                        FontSize = EmojiFontSize,
                        VerticalAlignment = VerticalAlignment.Center,
                        IsTextScaleFactorEnabled = false
                    };
                    if (!SocialReactions.IsCustom(reaction.Key)) text.FontFamily = EmojiFont;
                    item.Children.Add(text);
                }

                if (reaction.Count > 1)
                {
                    item.Children.Add(new TextBlock
                    {
                        Text = reaction.Count.ToString(CultureInfo.CurrentCulture),
                        Style = SocialNoteView.StyleOf("CaptionTextBlockStyle"),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(4, 0, 0, 0)
                    });
                }

                _root.Children.Add(item);
            }
        }
    }
}
