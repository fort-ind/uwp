using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Fort.ind_UWP
{
    sealed partial class App : Application
    {
        public App()
        {
            this.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            this.InitializeComponent();
            this.Suspending += OnSuspending;
            this.Resuming += OnResuming;
            this.EnteredBackground += OnEnteredBackground;
            MemoryService.Initialize();
        }

        private void OnUnhandledException(object sender, Windows.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            AppLog.Crash("App: unhandled exception - " + e.Message, e.Exception);
        }

        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLog.Error("App: a task's exception was never observed", e.Exception);
        }

        private void OnEnteredBackground(object sender, EnteredBackgroundEventArgs e)
        {
            try
            {
                MemoryService.OnEnteredBackground();
            }
            catch (Exception ex)
            {
                AppLog.Error("App: background memory trim failed", ex);
            }

            try
            {
                AudioPlayerService.OnEnteredBackground();
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not pause audio in the background", ex);
            }
        }

        public static bool ResumingFromTermination { get; private set; }

        public static bool WindowShown { get; private set; }

        protected override async void OnLaunched(Windows.ApplicationModel.Activation.LaunchActivatedEventArgs e)
        {
            bool showStartupErrorDialog = false;
            try
            {
                AccentColorService.ApplySavedAccent();
                AccentColorService.ApplyActiveAccentToCurrentView();

                Frame rootFrame = Window.Current.Content as Frame;

                if (rootFrame == null)
                {
                    rootFrame = new Frame();

                    rootFrame.NavigationFailed += OnNavigationFailed;

                    ResumingFromTermination = e.PreviousExecutionState == ApplicationExecutionState.Terminated;

                    ApplySavedTheme(rootFrame);

                    Window.Current.Content = rootFrame;
                }

                if (!e.PrelaunchActivated)
                {
                    var isFirstNavigation = rootFrame.Content == null;

                    var launchNavTag = JumpListService.ResolveNavTag(e.Arguments);
                    var composeRequested = JumpListService.IsComposeRequest(e.Arguments);

                    var pinnedGameUrl = GameTileService.ResolveGameUrl(e.Arguments);
                    if (pinnedGameUrl != null)
                    {
                        launchNavTag = AppConstants.NavigationGames;
                    }

                    if (isFirstNavigation)
                    {
                        rootFrame.Navigate(typeof(MainPage), launchNavTag);
                    }
                    else if (launchNavTag != null)
                    {
                        var mainPage = rootFrame.Content as MainPage;
                        if (mainPage != null)
                        {
                            mainPage.NavigateToTag(launchNavTag);
                        }
                    }

                    Window.Current.Activate();
                    WindowShown = true;

                    if (isFirstNavigation)
                    {
                        _composeAfterRestore = composeRequested;
                        var ignored = rootFrame.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                                                    RestoreSessionInBackground);
                    }
                    else if (composeRequested)
                    {
                        var ignoredCompose = rootFrame.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                                                           OpenComposeFromLaunch);
                    }

                    if (pinnedGameUrl != null)
                    {
                        var pinnedTileId = e.TileId;
                        var ignoredLaunch = rootFrame.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                                                          () => LaunchPinnedGame(pinnedGameUrl, pinnedTileId));
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Critical: OnLaunched failed", ex);
                showStartupErrorDialog = true;
            }

            if (showStartupErrorDialog)
            {
                try
                {
                    if (Window.Current.Content != null)
                    {
                        await DialogService.ShowMessageAsync(Window.Current.Content,
                                                             LocalizedStrings.Get("StartupErrorDialogTitle"),
                                                             LocalizedStrings.Get("StartupErrorDialogBody"),
                                                             LocalizedStrings.Get("DialogOk"));
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Error("Critical: startup error dialog failed", ex);
                }
            }
        }

        private static void ApplySavedTheme(Frame rootFrame)
        {
            if (rootFrame == null) return;

            try
            {
                switch (AppSettings.ReadString(AppConstants.SettingAppTheme, null))
                {
                    case AppConstants.ThemeLight: rootFrame.RequestedTheme = ElementTheme.Light; break;
                    case AppConstants.ThemeDark: rootFrame.RequestedTheme = ElementTheme.Dark; break;
                    default: rootFrame.RequestedTheme = ElementTheme.Default; break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("App: Failed to apply saved theme", ex);
            }
        }

        private async void RestoreSessionInBackground()
        {
            try
            {
                MemoryService.ApplyPrelaunchPolicy();

                await LocalStorageService.InitializeAsync();
                await ProfileService.TryRestoreSessionAsync();
                StartSocialNotifications();
                ProfileService.ResumeSignInInBackground();

                if (_composeAfterRestore)
                {
                    _composeAfterRestore = false;
                    OpenComposeFromLaunch();
                }

                await JumpListService.EnsureTasksAsync();
                await GameTileService.RefreshPinnedTilesAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("App: background session restore failed", ex);
            }
        }

        private bool _composeAfterRestore;

        private static async void OpenComposeFromLaunch()
        {
            try
            {
                var owner = Window.Current.Content;
                if (owner != null) await SocialWindows.ShowComposeAsync(owner, SocialComposeMode.New, null);
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not open the composer from the jump list", ex);
            }
        }

        private static void StartSocialNotifications()
        {
            SocialContentService.Initialize();
            SocialFollowService.Initialize();
            SocialNoteService.Initialize();
            SocialNoteCapture.Initialize();
            SocialChatService.Initialize();
            SocialChatCapture.Initialize();
            SocialTimelineCapture.Initialize();
            SocialNotificationService.Initialize();
            SocialNotificationService.ReconcileInBackground();
            SocialFeedTileService.ReconcileInBackground();
        }

        protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)
        {
            base.OnBackgroundActivated(args);

            try
            {
                if (SocialNotificationService.IsBackgroundCheck(args.TaskInstance))
                {
                    await SocialNotificationService.RunBackgroundCheckAsync(args.TaskInstance);
                }
                else if (SocialFeedTileService.IsBackgroundCheck(args.TaskInstance))
                {
                    await SocialFeedTileService.RunBackgroundCheckAsync(args.TaskInstance);
                }
                else if (SocialToastActions.IsToastAction(args.TaskInstance))
                {
                    await SocialToastActions.RunAsync(args.TaskInstance);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("App: background activation failed", ex);
            }
        }

        protected override void OnShareTargetActivated(ShareTargetActivatedEventArgs args)
        {
            try
            {
                AccentColorService.ApplySavedAccent();
                AccentColorService.ApplyActiveAccentToCurrentView();
                AppearanceService.EnsureLoaded();

                var frame = new Frame();
                frame.NavigationFailed += OnNavigationFailed;
                AppearanceService.ApplyThemeTo(frame);
                Window.Current.Content = frame;

                frame.Navigate(typeof(SocialSharePage), args.ShareOperation);
                Window.Current.Activate();
                WindowShown = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("App: share activation failed", ex);
            }
        }

        private sealed class ToastTarget
        {
            public ToastTarget(string open, string noteId, string userId, string roomId, bool invitations, string account, bool restore)
            {
                Open = open;
                NoteId = noteId;
                UserId = userId;
                RoomId = roomId;
                Invitations = invitations;
                Account = account;
                Restore = restore;
            }

            public string Open { get; private set; }

            public string NoteId { get; private set; }

            public string UserId { get; private set; }

            public string RoomId { get; private set; }

            public bool Invitations { get; private set; }

            public string ChatKey
            {
                get { return !string.IsNullOrEmpty(RoomId) ? SocialChatKeys.ForRoom(RoomId) : UserId; }
            }

            public bool OpensChat
            {
                get
                {
                    return string.Equals(Open, AppConstants.ToastOpenChat, StringComparison.Ordinal)
                           && (!string.IsNullOrEmpty(ChatKey) || Invitations);
                }
            }

            public string NavigationTag
            {
                get { return OpensChat && LabsService.ChatEnabled ? AppConstants.NavigationChat : AppConstants.NavigationSocial; }
            }

            public string Account { get; private set; }

            public bool Restore { get; private set; }

            public bool OpensNotifications
            {
                get { return string.Equals(Open, AppConstants.ToastOpenNotifications, StringComparison.Ordinal); }
            }

            public bool OpensNote
            {
                get { return string.Equals(Open, AppConstants.ToastOpenNote, StringComparison.Ordinal) && !string.IsNullOrEmpty(NoteId); }
            }
        }

        private static ToastTarget ReadToastTarget(IActivatedEventArgs args)
        {
            var toastArgs = args as ToastNotificationActivatedEventArgs;
            if (toastArgs == null || string.IsNullOrEmpty(toastArgs.Argument)) return null;

            try
            {
                var parsed = ToastArguments.Parse(toastArgs.Argument);
                string open;
                if (!parsed.TryGetValue(AppConstants.ToastArgumentOpen, out open)) return null;

                string noteId;
                string userId;
                string roomId;
                string invitations;
                string account;
                string restore;
                parsed.TryGetValue(AppConstants.ToastArgumentNote, out noteId);
                parsed.TryGetValue(AppConstants.ToastArgumentUser, out userId);
                parsed.TryGetValue(AppConstants.ToastArgumentRoom, out roomId);
                parsed.TryGetValue(AppConstants.ToastArgumentInvitations, out invitations);
                parsed.TryGetValue(AppConstants.ToastArgumentAccount, out account);
                parsed.TryGetValue(AppConstants.ToastArgumentRestore, out restore);

                var target = new ToastTarget(open, noteId, userId, roomId, !string.IsNullOrEmpty(invitations), account, !string.IsNullOrEmpty(restore));
                return target.OpensNotifications || target.OpensNote || target.OpensChat ? target : null;
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not read the toast arguments", ex);
                return null;
            }
        }

        private static void ShowToastTarget(MainPage mainPage, ToastTarget target)
        {
            if (mainPage == null || target == null) return;

            try
            {
                if (target.OpensChat)
                {
                    if (!LabsService.ChatEnabled || !SocialContentService.IsCurrentAccount(target.Account)) return;

                    if (target.Invitations)
                    {
                        mainPage.ShowChatInvitations();
                        return;
                    }

                    if (target.Restore)
                    {
                        var typed = SocialToastActions.TakeFailedChatReply(target.Account, target.ChatKey);
                        SocialChatService.ReturnToDraft(target.ChatKey, typed);
                    }

                    mainPage.ShowChat(target.ChatKey);
                    return;
                }

                if (target.OpensNotifications || !SocialContentService.IsCurrentAccount(target.Account))
                {
                    mainPage.ShowSocialNotifications();
                    return;
                }

                var restored = false;
                if (target.Restore)
                {
                    var text = SocialToastActions.TakeFailedReply(target.Account, target.NoteId);
                    if (!string.IsNullOrEmpty(text))
                    {
                        SocialDraftService.SaveReplyDraft(target.Account, target.NoteId,
                                                          SocialComposeDraft.Create(text, null, null, false, null, null, null, null,
                                                                                    null, target.NoteId, null));
                        restored = true;
                    }
                }

                mainPage.ShowSocialThread(target.NoteId, restored);
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not open the toast's note", ex);
            }
        }

        private static async void LaunchPinnedGame(string url, string tileId)
        {
            try
            {
                var game = await GameTileService.FindPinnedGameAsync(url);
                if (game != null)
                {
                    await WebLauncher.LaunchAsync(game.Url);
                }
                else if (GameTileService.IsTileFor(tileId, url))
                {
                    await OfferToUnpinMissingGameAsync(tileId);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not launch the pinned game", ex);
            }
        }

        private static async Task OfferToUnpinMissingGameAsync(string tileId)
        {
            var owner = Window.Current.Content;

            var unpin = await DialogService.ShowActionMessageAsync(owner,
                                                                   LocalizedStrings.Get("MissingPinnedGameDialogTitle"),
                                                                   LocalizedStrings.Get("MissingPinnedGameDialogBody"),
                                                                   LocalizedStrings.Get("MissingPinnedGameDialogUnpin"),
                                                                   LocalizedStrings.Get("MissingPinnedGameDialogKeep"));
            if (!unpin) return;

            if (await GameTileService.UnpinTileAsync(tileId))
            {
                AutomationHelper.AnnounceStatus(owner,
                                                LocalizedStrings.Get("MissingPinnedGameUnpinnedAnnouncement"),
                                                "MissingPinnedGame");
            }
        }

        protected override async void OnActivated(Windows.ApplicationModel.Activation.IActivatedEventArgs args)
        {
            try
            {
                var protocolArgs = args.Kind == Windows.ApplicationModel.Activation.ActivationKind.Protocol
                                   ? args as Windows.ApplicationModel.Activation.ProtocolActivatedEventArgs
                                   : null;

                Frame rootFrame = Window.Current.Content as Frame;
                var isColdStart = rootFrame == null || rootFrame.Content == null;
                var toastTarget = ReadToastTarget(args);

                if (isColdStart)
                {
                    AccentColorService.ApplySavedAccent();
                    AccentColorService.ApplyActiveAccentToCurrentView();

                    if (rootFrame == null)
                    {
                        rootFrame = new Frame();
                        rootFrame.NavigationFailed += OnNavigationFailed;

                        ResumingFromTermination = args.PreviousExecutionState == ApplicationExecutionState.Terminated;

                        ApplySavedTheme(rootFrame);
                        Window.Current.Content = rootFrame;
                    }

                    rootFrame.Navigate(typeof(MainPage), toastTarget != null ? toastTarget.NavigationTag : null);
                }
                else if (toastTarget != null)
                {
                    ShowToastTarget(rootFrame.Content as MainPage, toastTarget);
                }

                Window.Current.Activate();
                WindowShown = true;

                if (isColdStart)
                {
                    await rootFrame.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () => { });

                    MemoryService.ApplyPrelaunchPolicy();

                    await LocalStorageService.InitializeAsync();
                    await ProfileService.TryRestoreSessionAsync();
                    StartSocialNotifications();
                    if (protocolArgs == null) ProfileService.ResumeSignInInBackground();

                    if (toastTarget != null && (toastTarget.OpensNote || toastTarget.OpensChat))
                    {
                        ShowToastTarget(rootFrame.Content as MainPage, toastTarget);
                    }
                }

                MisskeyAuthResult signInResult = null;
                if (protocolArgs != null)
                {
                    Debug.WriteLine($"OnActivated: protocol callback received for {protocolArgs.Uri.Scheme}://{protocolArgs.Uri.Host}");

                    signInResult = await MisskeyAuthService.HandleProtocolActivationAsync(protocolArgs.Uri);
                    if (signInResult != null && signInResult.Success)
                    {
                        await ProfileService.ApplySignInResultAsync(signInResult);
                    }
                }

                if (isColdStart)
                {
                    await JumpListService.EnsureTasksAsync();
                    await GameTileService.RefreshPinnedTilesAsync();
                }

                if (signInResult != null && !signInResult.Success)
                {
                    await ShowSignInFailedAsync(signInResult.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("OnActivated failed", ex);
            }
        }

        private static async Task ShowSignInFailedAsync(string reason)
        {
            try
            {
                var body = string.IsNullOrWhiteSpace(reason)
                           ? LocalizedStrings.Get("SignInFailedDialogBody")
                           : LocalizedStrings.Format("SignInFailedDialogBodyFormat", reason);

                await DialogService.ShowMessageAsync(Window.Current.Content,
                                                     LocalizedStrings.Get("SignInFailedDialogTitle"),
                                                     body,
                                                     LocalizedStrings.Get("DialogOk"));
            }
            catch (Exception ex)
            {
                AppLog.Error("App: could not report the sign-in failure", ex);
            }
        }

        private async void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            e.Handled = true;

            try
            {
                AppLog.Error($"App: navigation to {e.SourcePageType.FullName} failed", e.Exception);

                await DialogService.ShowMessageAsync(Window.Current.Content,
                                                     LocalizedStrings.Get("NavigationErrorDialogTitle"),
                                                     LocalizedStrings.Get("NavigationErrorDialogBody"),
                                                     LocalizedStrings.Get("DialogOk"));
            }
            catch (Exception ex)
            {
                AppLog.Error("Error dialog failed", ex);
            }
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            SuspendingDeferral deferral = e.SuspendingOperation.GetDeferral();

            try
            {
                SocialNotificationService.OnSuspending();
                SocialNoteCapture.OnSuspending();
                SocialChatCapture.OnSuspending();
                SocialTimelineCapture.OnSuspending();

                if (WindowShown && !SocialNotificationService.OwnsBadge && !LiveTileService.TileCleared)
                {
                    LiveTileService.UpdateBadgeGlyph(LiveTileService.NewContentBadgeGlyph);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("App: suspend badge update failed", ex);
            }
            finally
            {
                deferral.Complete();
            }
        }

        private void OnResuming(object sender, object e)
        {
            try
            {
                if (!SocialNotificationService.OwnsBadge)
                {
                    LiveTileService.ClearBadge();
                }

                SocialNotificationService.OnResuming();
                SocialNoteCapture.OnResuming();
                SocialChatCapture.OnResuming();
                SocialTimelineCapture.OnResuming();
                SocialChatService.OnResuming();
                SocialFeedTileService.OnResuming();
            }
            catch (Exception ex)
            {
                AppLog.Error("App: resume badge clear failed", ex);
            }
        }
    }
}
