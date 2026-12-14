using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public static class SocialMemoService
    {
        public const int MaxLength = 2048;

        public static async Task<SocialUserDetail> EditAsync(UIElement owner, SocialUserDetail detail)
        {
            if (detail == null || detail.User == null) return null;
            if (!await SocialPermissions.EnsureAsync(owner, SocialPermissions.WriteAccount, SocialSignInPrompt.Profile)) return null;

            var name = SocialNoteItem.DisplayNameOf(detail.User);
            var saved = Normalize(detail.Memo);

            var box = new TextBox
            {
                Text = saved,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MaxLength = MaxLength,
                MinHeight = 96,
                MaxHeight = 240,
                PlaceholderText = LocalizedStrings.Get("SocialMemoPlaceholder")
            };
            ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
            AutomationProperties.SetName(box, LocalizedStrings.Format("SocialMemoBoxNameFormat", name));

            var description = new TextBlock
            {
                Text = LocalizedStrings.Get("SocialMemoDescription"),
                Style = SocialNoteView.StyleOf("BodyTextBlockStyle"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };

            var panel = new StackPanel { MinWidth = 320 };
            panel.Children.Add(description);
            panel.Children.Add(box);

            var dialog = new ContentDialog
            {
                Title = LocalizedStrings.Format("SocialMemoDialogTitleFormat", name),
                Content = panel,
                PrimaryButtonText = LocalizedStrings.Get("SocialMemoSave"),
                CloseButtonText = LocalizedStrings.Get("DialogCancel"),
                DefaultButton = ContentDialogButton.Primary
            };

            var choice = await DialogService.ShowAsync(owner, dialog);
            if (choice != ContentDialogResult.Primary) return null;

            var memo = Normalize(box.Text);
            if (string.Equals(memo, saved, StringComparison.Ordinal)) return null;

            var token = await MisskeyAuthService.TryGetTokenAsync();
            var result = await SocialApiService.UpdateMemoAsync(token, detail.User.Id, memo, CancellationToken.None);
            if (result.Status == SocialApiStatus.PermissionDenied)
            {
                SocialPermissions.Forget(SocialPermissions.WriteAccount);
                await SocialPermissions.OfferSignInAsync(owner, SocialSignInPrompt.Profile);
                return null;
            }

            if (result.Status != SocialApiStatus.Ok)
            {
                await DialogService.ShowMessageAsync(owner,
                                                     LocalizedStrings.Format("SocialMemoFailedTitleFormat", name),
                                                     LocalizedStrings.Get(SocialApiService.ConnectionMessageKey(result.Status) ?? "SocialMemoFailedBody"),
                                                     LocalizedStrings.Get("DialogOk"));
                return null;
            }

            var updated = detail.WithMemo(memo.Length == 0 ? null : memo);
            SocialFollowService.Publish(updated);
            AutomationHelper.AnnounceStatus(owner,
                                            LocalizedStrings.Get(memo.Length == 0 ? "SocialMemoClearedAnnouncement" : "SocialMemoSavedAnnouncement"),
                                            "SocialMemo");
            return updated;
        }

        private static string Normalize(string memo)
        {
            return string.IsNullOrWhiteSpace(memo) ? "" : memo.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        }
    }
}
