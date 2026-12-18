using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    public sealed partial class SocialUserPage : Page, IReleasablePage, IReopenablePage, IImmersiveWindowPage, ITrimmablePage
    {
        private SocialUserWindowArgs _args;

        public SocialUserPage()
        {
            this.InitializeComponent();

            ProfileView.FollowListRequested += ProfileView_FollowListRequested;
            ProfileView.ProfileLoaded += ProfileView_ProfileLoaded;
        }

        public event EventHandler TitleBarChanged
        {
            add { ProfileView.TitleBarChanged += value; }
            remove { ProfileView.TitleBarChanged -= value; }
        }

        public bool ExtendsUnderTitleBar
        {
            get { return ProfileView.ExtendsUnderTitleBar; }
        }

        public ElementTheme TitleBarTheme
        {
            get { return ProfileView.TitleBarTheme; }
        }

        public void SetTitleBarInset(double inset)
        {
            ProfileView.SetTitleBarInset(inset);
        }

        internal bool Shows(SocialUserWindowArgs args)
        {
            return args != null && _args != null && string.Equals(args.UserId, _args.UserId, StringComparison.Ordinal);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            try
            {
                if (e.NavigationMode == NavigationMode.Back && Shows(e.Parameter as SocialUserWindowArgs))
                {
                    if (!SocialContentService.IsCurrentAccount(_args.AccountId)) WindowManagerService.CloseCurrentWindow();
                    return;
                }

                Show(e.Parameter as SocialUserWindowArgs);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialUserPage: could not show the profile", ex);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);

            if (SocialThreads.IsInPlacePage(e.SourcePageType) || (DeviceKind.IsPhone && IsForwardFromHere(e))) ProfileView.KeepListsOnNextUnload = true;
        }

        private static bool IsForwardFromHere(NavigationEventArgs e)
        {
            return e.NavigationMode == NavigationMode.New && e.SourcePageType != typeof(SocialUserPage);
        }

        public void Reopen(object parameter)
        {
            var args = parameter as SocialUserWindowArgs;
            if (args == null || _args == null) return;

            if (!SocialContentService.IsCurrentAccount(args.AccountId))
            {
                WindowManagerService.CloseCurrentWindow();
            }
        }

        public void Release()
        {
            ProfileView.Release();
        }

        public void Trim()
        {
            ProfileView.Trim();
        }

        private void Show(SocialUserWindowArgs args)
        {
            if (args == null) return;

            if (!SocialContentService.IsCurrentAccount(args.AccountId))
            {
                WindowManagerService.CloseCurrentWindow();
                return;
            }

            _args = args;
            ProfileView.ShowUser(args.UserId, args.Handle, args.User, args.Detail);
        }

        private void ProfileView_ProfileLoaded(object sender, SocialUserDetail detail)
        {
            WindowManagerService.SetCurrentWindowTitle(SocialNoteItem.DisplayNameOf(detail.User));
        }

        private void ProfileView_FollowListRequested(object sender, SocialFollowList list)
        {
            try
            {
                if (_args == null || Frame == null) return;

                Frame.NavigateDeeper(typeof(SocialUserListPage),
                               new SocialUserListArgs(_args.AccountId, _args.UserId, ProfileView.Handle, ProfileView.User, list));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialUserPage: could not open the follow list", ex);
            }
        }
    }
}
