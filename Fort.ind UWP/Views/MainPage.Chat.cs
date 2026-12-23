using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage : Page
    {
        private void AddChatHandlers(EventHookups handlers)
        {
            handlers.Add(() => LabsService.ChatChanged += OnChatLabChanged,
                         () => LabsService.ChatChanged -= OnChatLabChanged)
                    .Add(() => SocialChatService.UnreadChanged += OnChatUnreadChanged,
                         () => SocialChatService.UnreadChanged -= OnChatUnreadChanged);
        }

        private void OnChatLabChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("MainPage: could not apply the chat lab", () =>
            {
                UpdateChatNavItem();
                if (!LabsService.ChatEnabled) LeaveChat();
            });
        }

        private void OnChatUnreadChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("MainPage: could not update the chat nav item", UpdateChatNavItem);
        }

        private void UpdateChatNavItem()
        {
            var enabled = LabsService.ChatEnabled;
            _chatItem.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

            var count = enabled ? SocialChatService.UnreadCount : 0;
            _chatItem.Content = count > 0
                                ? LocalizedStrings.Format("MainChatUnreadFormat", count)
                                : LocalizedStrings.Get("MainChat/Content");
            AutomationProperties.SetName(_chatItem, count > 0
                                                    ? LocalizedStrings.Format("MainChatUnreadAutomationFormat", count)
                                                    : LocalizedStrings.Get("MainChat/Content"));
        }

        private void LeaveChat()
        {
            var ignored = WindowManagerService.CloseWhereAsync(key => string.Equals(key, AppConstants.NavigationChat, StringComparison.Ordinal)
                                                                      || key.StartsWith(AppConstants.WindowKeyChatPrefix, StringComparison.Ordinal));

            if (IsChatPage(ContentFrame.CurrentSourcePageType))
            {
                SelectNavItemForTag(AppConstants.NavigationLatestNews);
                ShowContent(AppConstants.NavigationLatestNews);
            }

            var stack = ContentFrame.BackStack;
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (IsChatPage(stack[i].SourcePageType)) stack.RemoveAt(i);
            }

            UpdateBackButton();
        }

        internal void ShowChat(string key)
        {
            try
            {
                if (!LabsService.ChatEnabled) return;
                if (HoldForUnsavedChanges(() => ShowChat(key))) return;

                var conversation = ContentFrame.Content as SocialChatConversationPage;
                if (conversation != null && conversation.Shows(key)) return;

                if (!(ContentFrame.Content is SocialChatPage)) NavigateToTag(AppConstants.NavigationChat);

                var page = ContentFrame.Content as SocialChatPage;
                if (page != null && !string.IsNullOrEmpty(key)) page.OpenConversation(key);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the chat", ex);
            }
        }

        internal void ShowChatInvitations()
        {
            try
            {
                if (!LabsService.ChatEnabled) return;
                if (HoldForUnsavedChanges(ShowChatInvitations)) return;

                if (!(ContentFrame.Content is SocialChatPage)) NavigateToTag(AppConstants.NavigationChat);

                var page = ContentFrame.Content as SocialChatPage;
                if (page != null) page.ShowInvitations();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not open the chat invitations", ex);
            }
        }

        private static bool IsChatPage(Type pageType)
        {
            return pageType == typeof(SocialChatPage) || pageType == typeof(SocialChatConversationPage);
        }

        internal void RetitleConversation(string title)
        {
            if (ContentFrame.Content is SocialChatConversationPage) TitleSubPage(title);
        }
    }
}
