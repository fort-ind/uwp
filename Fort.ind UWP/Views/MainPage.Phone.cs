using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using WinUI = Microsoft.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage
    {
        private readonly UISettings _systemColors = new UISettings();

        private bool _closingInPlacePage;

        private SocialUserPage _userPage;

        private int _menuChanges;

        private bool _searchTakesFocus;

        private void PhoneNavView_ItemInvoked(WinUI.NavigationView sender, WinUI.NavigationViewItemInvokedEventArgs args)
        {
            ShowInvokedItem(args.IsSettingsInvoked, args.InvokedItemContainer);
        }

        private void PhoneNavView_SelectionChanged(WinUI.NavigationView sender, WinUI.NavigationViewSelectionChangedEventArgs args)
        {
            var phoneMenu = _menu as PhoneShellMenu;
            if (!_navViewInitialized || phoneMenu == null || phoneMenu.IsSelecting || args.SelectedItemContainer == null) return;

            var tag = args.IsSettingsSelected ? AppConstants.NavigationSettings : args.SelectedItemContainer.Tag as string;
            if (tag == null || ContentFrame.CurrentSourcePageType == PageTypeFor(tag)) return;

            ShowInvokedItem(args.IsSettingsSelected, args.SelectedItemContainer);
        }

        private void WatchPhoneMenu()
        {
            PhoneNavView.RegisterPropertyChangedCallback(WinUI.NavigationView.IsPaneOpenProperty, OnPhoneMenuOpenChanged);
        }

        private async void OnPhoneMenuOpenChanged(DependencyObject sender, DependencyProperty property)
        {
            try
            {
                var change = ++_menuChanges;
                _searchTakesFocus = false;
                if (!PhoneNavView.IsPaneOpen) return;

                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { });
                await Task.Delay(AppConstants.PhoneMenuOpenMilliseconds);

                if (change == _menuChanges) _searchTakesFocus = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not follow the phone menu", ex);
                _searchTakesFocus = true;
            }
        }

        private void NavSearchBox_GettingFocus(UIElement sender, GettingFocusEventArgs args)
        {
            if (!_searchTakesFocus) args.Cancel = true;
        }

        private void ClosePhoneMenuAfterSearch()
        {
            if (DeviceKind.IsPhone) ClosePaneUnlessExpanded();
        }

        private void SetupPhoneScreen()
        {
            UpdateStatusBarColors();
        }

        private void UpdateStatusBarColors()
        {
            PhoneStatusBar.Paint(AppearanceService.SurfaceColor, AppearanceService.IsEffectiveThemeDark(), s_accessibilitySettings.HighContrast);
        }

        private void AddPhoneHandlers(EventHookups handlers)
        {
            if (!DeviceKind.IsPhone) return;

            handlers.Add(() =>
                         {
                             var keyboard = InputPane.GetForCurrentView();
                             keyboard.Showing += OnKeyboardShowing;
                             keyboard.Hiding += OnKeyboardHiding;
                         },
                         () =>
                         {
                             var keyboard = InputPane.GetForCurrentView();
                             keyboard.Showing -= OnKeyboardShowing;
                             keyboard.Hiding -= OnKeyboardHiding;
                         })
                    .Add(() => _systemColors.ColorValuesChanged += OnSystemColorsChanged,
                         () => _systemColors.ColorValuesChanged -= OnSystemColorsChanged);
        }

        private void OnSystemColorsChanged(UISettings sender, object args)
        {
            Dispatcher.RunGuarded("MainPage: could not follow the phone's theme", AppearanceService.RepaintThemeDependentChrome);
        }

        private async void OnKeyboardShowing(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            try
            {
                if (DialogService.IsDialogOpen) return;

                KeyboardRoom.Make(ContentHost, args.OccludedRect.Height);
                args.EnsuredFocusedElementInView = true;

                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    var focused = FocusManager.GetFocusedElement() as FrameworkElement;
                    if (focused != null) focused.StartBringIntoView();
                });
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not make room for the keyboard", ex);
            }
        }

        private void OnKeyboardHiding(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            try
            {
                KeyboardRoom.Make(ContentHost, 0);
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not take back the keyboard's room", ex);
            }
        }

        internal bool OpenInPlace(WindowRequest request)
        {
            try
            {
                if (HoldForUnsavedChanges(() => OpenInPlace(request))) return true;

                var composer = ContentFrame.Content as SocialComposePage;
                if (composer != null && request.PageType == typeof(SocialComposePage))
                {
                    composer.Reopen(request.Parameter);
                    TitleInPlacePage(composer, request.Parameter);
                    return true;
                }

                var profile = ContentFrame.Content as SocialUserPage;
                if (profile != null && profile.Shows(request.Parameter as SocialUserWindowArgs)) return true;

                var conversation = ContentFrame.Content as SocialChatConversationPage;
                var chat = request.Parameter as SocialChatArgs;
                if (conversation != null && chat != null && conversation.Shows(chat.Key)) return true;

                return ContentFrame.Navigate(request.PageType, request.Parameter);
            }
            catch (Exception ex)
            {
                AppLog.Error($"MainPage: could not open {request.Key} in place", ex);
                return false;
            }
        }

        internal void CloseInPlacePage()
        {
            if (_closingInPlacePage) return;
            _closingInPlacePage = true;

            Dispatcher.RunGuarded("MainPage: could not close a page", () =>
            {
                _closingInPlacePage = false;
                if (!IsInPlacePage(ContentFrame.CurrentSourcePageType)) return;

                if (ContentFrame.CanGoBack) ContentFrame.GoBack();
                else FallBackToHome(ContentFrame.CurrentSourcePageType);
            });
        }

        internal void CloseWindowPages()
        {
            var stack = ContentFrame.BackStack;
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (IsWindowPage(stack[i].SourcePageType)) stack.RemoveAt(i);
            }

            if (IsWindowPage(ContentFrame.CurrentSourcePageType)) CloseInPlacePage();
        }

        private void TrackUserPage(Page current)
        {
            var shown = current as SocialUserPage;
            if (shown != null)
            {
                _userPage = shown;
                return;
            }

            if (_userPage == null || ContentFrame.BackStack.Any(entry => entry.SourcePageType == typeof(SocialUserPage))) return;

            UnloadPage(_userPage);
            _userPage = null;
        }

        private bool TitleInPlacePage(Page page, object parameter)
        {
            if (!DeviceKind.IsPhone) return false;

            var title = InPlaceTitle(page, parameter);
            if (string.IsNullOrEmpty(title)) return false;

            TitleSubPage(title);
            return true;
        }

        internal void RetitleInPlacePage(string title)
        {
            if (!string.IsNullOrEmpty(title) && IsWindowPage(ContentFrame.CurrentSourcePageType)) TitleSubPage(title);
        }

        private static string InPlaceTitle(Page page, object parameter)
        {
            var compose = page is SocialComposePage ? parameter as SocialComposeArgs : null;
            if (compose != null) return SocialComposePage.TitleFor(compose.Mode);

            var user = page is SocialUserPage ? parameter as SocialUserWindowArgs : null;
            if (user != null) return UserTitle(user.User, user.Handle);

            var list = page is SocialUserListPage ? parameter as SocialUserListArgs : null;
            if (list != null) return UserTitle(list.User, list.Handle);

            return page is SocialScheduledPage || page is SocialAnnouncementsPage
                   ? HeaderFor(AppSettings.ReadString(AppConstants.SettingLastNavTag, null))
                   : null;
        }

        private static string UserTitle(SocialUser user, string handle)
        {
            var title = user == null ? handle : SocialNoteItem.DisplayNameOf(user);
            return string.IsNullOrWhiteSpace(title) ? LocalizedStrings.Get("WindowTitleProfile") : title;
        }

        private bool PruneInPlaceBackStack(Type currentPageType)
        {
            if (!DeviceKind.IsPhone || !IsInPlacePage(currentPageType)) return false;

            var stack = ContentFrame.BackStack;
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].SourcePageType == typeof(LoginPage)) stack.RemoveAt(i);
            }

            while (stack.Count > AppConstants.ContentBackStackLimit)
            {
                stack.RemoveAt(1);
            }

            return true;
        }

        private static bool IsInPlacePage(Type type)
        {
            return IsWindowPage(type)
                   || SocialThreads.IsInPlacePage(type)
                   || type == typeof(SocialUserListPage)
                   || type == typeof(SocialScheduledPage)
                   || type == typeof(SocialAnnouncementsPage)
                   || type == typeof(SocialChatConversationPage);
        }

        private static bool IsWindowPage(Type type)
        {
            return type == typeof(SocialUserPage) || type == typeof(SocialComposePage);
        }
    }
}
