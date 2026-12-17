using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;

namespace Fort.ind_UWP
{
    public static class SocialAchievementList
    {
        private const string AchievementGlyph = "";

        private const double ListWidth = 320;

        private const double ListMaxHeight = 420;

        public static void ShowAt(FrameworkElement anchor, IReadOnlyList<SocialAchievement> achievements, string ownerName,
                                  TextBlock secondaryBrushSource)
        {
            if (anchor == null || achievements == null || achievements.Count == 0) return;

            var list = new ListView
            {
                Width = ListWidth,
                MaxHeight = ListMaxHeight,
                SelectionMode = ListViewSelectionMode.None,
                IsItemClickEnabled = false
            };
            AutomationProperties.SetName(list, string.IsNullOrEmpty(ownerName)
                                               ? LocalizedStrings.Get("SocialAchievementsListName")
                                               : LocalizedStrings.Format("SocialAchievementsListNameFormat", ownerName));

            foreach (var achievement in achievements)
            {
                list.Items.Add(ItemFor(achievement, secondaryBrushSource));
            }

            var heading = new TextBlock
            {
                Text = achievements.Count == 1
                       ? LocalizedStrings.Get("SocialProfileAchievementsOne")
                       : LocalizedStrings.Format("SocialProfileAchievementsFormat", achievements.Count),
                Style = SocialNoteView.StyleOf("BaseTextBlockStyle"),
                Margin = new Thickness(12, 0, 12, 8)
            };
            if (ApiContracts.Has1803) AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);

            var panel = new StackPanel();
            panel.Children.Add(heading);
            panel.Children.Add(list);

            var flyout = new Flyout { Content = panel, Placement = FlyoutPlacementMode.Bottom };
            flyout.ShowAt(anchor);
        }

        private static ListViewItem ItemFor(SocialAchievement achievement, TextBlock secondaryBrushSource)
        {
            var title = SocialAchievements.Title(achievement.Name) ?? achievement.Name;
            var description = SocialAchievements.Description(achievement.Name);
            var date = LocalizedStrings.Format("SocialAchievementUnlockedFormat", RelativeTime.FormatDate(achievement.UnlockedAt));

            var grid = new Grid { Padding = new Thickness(0, 8, 0, 8) };
            PanelGap.SetColumns(grid, 12);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = new FontIcon
            {
                Glyph = AchievementGlyph,
                FontSize = 20,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0),
                IsTextScaleFactorEnabled = false
            };
            AutomationProperties.SetAccessibilityView(icon, AccessibilityView.Raw);
            grid.Children.Add(icon);

            var text = new StackPanel();
            Grid.SetColumn(text, 1);
            text.Children.Add(new TextBlock
            {
                Text = title,
                Style = SocialNoteView.StyleOf("BaseTextBlockStyle"),
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrEmpty(description))
            {
                text.Children.Add(Caption(description, secondaryBrushSource));
            }
            text.Children.Add(Caption(date, secondaryBrushSource));
            grid.Children.Add(text);

            var item = new ListViewItem
            {
                Content = grid,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            AutomationProperties.SetName(item, string.IsNullOrEmpty(description)
                                               ? LocalizedStrings.Format("SocialAchievementAutomationShortFormat", title, date)
                                               : LocalizedStrings.Format("SocialAchievementAutomationFormat", title, description, date));
            return item;
        }

        private static TextBlock Caption(string value, TextBlock secondaryBrushSource)
        {
            var caption = new TextBlock
            {
                Text = value,
                Style = SocialNoteView.StyleOf("CaptionTextBlockStyle"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };
            if (secondaryBrushSource != null)
            {
                BindingOperations.SetBinding(caption, TextBlock.ForegroundProperty,
                                             new Binding { Source = secondaryBrushSource, Path = new PropertyPath("Foreground") });
            }

            return caption;
        }
    }
}
