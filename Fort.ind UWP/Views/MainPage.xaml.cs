using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.ApplicationModel.Core;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage : Page
    {
        internal static MainPage Current { get; private set; }

        private IReadOnlyList<SearchItem> _allSearchItems = SearchCatalog.GetStaticItems();

        private readonly Debouncer _searchDebounce = new Debouncer();

        private readonly EventHookups _handlers = new EventHookups();

        private bool _navViewInitialized = false;

        private string _navAvatarUrl = null;

        private readonly ShellMenu _menu;

        private readonly ContentControl _profileItem;

        private readonly ContentControl _chatItem;

        private readonly ContentControl _socialItem;

        public MainPage()
        {
            this.InitializeComponent();
            ShortcutHints.Hide(this);

            if (NavView != null)
            {
                _menu = new DesktopShellMenu(NavView);
                NavView.RegisterPropertyChangedCallback(NavigationView.IsPaneOpenProperty, NavView_IsPaneOpenChanged);
                _profileItem = ProfileNavItem;
                _chatItem = ChatNavItem;
                _socialItem = SocialNavItem;
            }
            else
            {
                _menu = new PhoneShellMenu(PhoneNavView);
                _profileItem = PhoneProfileNavItem;
                _chatItem = PhoneChatNavItem;
                _socialItem = PhoneSocialNavItem;
            }

            Current = this;

            AddBackAccelerators();

            ApplySavedAppearance();

            SetupTitleBar();
            UpdateProfileNavItem();
            UpdateChatNavItem();
            UpdateSocialNavItem();
            AttachOpenInNewWindowMenus();
            NavSearchInk.TextWritten += NavSearchInk_TextWritten;
            AddHandlers();

            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                              () => LoadSitemapItems());
            ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                          () => UpdateLiveTile());
            ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                          () => OfferUpdateIfAvailable());
            ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                                          () => MediaCacheService.TrimIfOverLimitInBackground());

            Unloaded += MainPage_Unloaded;
            Loaded += MainPage_Loaded;
        }

        private void AddHandlers()
        {
            AddAudioHandler(_handlers);
            AddPhoneHandlers(_handlers);

            _handlers.Add(() => ProfileService.AuthStateChanged += OnAuthStateChanged,
                          () => ProfileService.AuthStateChanged -= OnAuthStateChanged)
                     .Add(() => this.AddThemeChanged(OnActualThemeChanged),
                          () => this.RemoveThemeChanged(OnActualThemeChanged))
                     .Add(() => AppearanceService.Changed += OnAppearanceChanged,
                          () => AppearanceService.Changed -= OnAppearanceChanged)
                     .Add(() =>
                          {
                              var coreTitleBar = CoreApplication.GetCurrentView().TitleBar;
                              coreTitleBar.LayoutMetricsChanged += OnTitleBarLayoutMetricsChanged;
                              coreTitleBar.IsVisibleChanged += OnTitleBarIsVisibleChanged;
                          },
                          () =>
                          {
                              try
                              {
                                  var coreTitleBar = CoreApplication.GetCurrentView().TitleBar;
                                  coreTitleBar.LayoutMetricsChanged -= OnTitleBarLayoutMetricsChanged;
                                  coreTitleBar.IsVisibleChanged -= OnTitleBarIsVisibleChanged;
                              }
                              catch (Exception ex)
                              {
                                  AppLog.Error("MainPage: Failed to remove title bar handlers", ex);
                              }
                          },
                          () => ApplyTitleBarLayoutMetrics(CoreApplication.GetCurrentView().TitleBar))
                     .Add(() => s_accessibilitySettings.HighContrastChanged += OnHighContrastChanged,
                          () => s_accessibilitySettings.HighContrastChanged -= OnHighContrastChanged,
                          UpdateTitleBarColors)
                     .Add(() => SystemNavigationManager.GetForCurrentView().BackRequested += OnSystemBackRequested,
                          () =>
                          {
                              try
                              {
                                  SystemNavigationManager.GetForCurrentView().BackRequested -= OnSystemBackRequested;
                              }
                              catch (Exception ex)
                              {
                                  AppLog.Error("MainPage: Failed to remove system back handler", ex);
                              }
                          })
                     .Add(() => Window.Current.CoreWindow.PointerPressed += OnCoreWindowPointerPressed,
                          () =>
                          {
                              try
                              {
                                  Window.Current.CoreWindow.PointerPressed -= OnCoreWindowPointerPressed;
                              }
                              catch (Exception ex)
                              {
                                  AppLog.Error("MainPage: Failed to remove mouse back handler", ex);
                              }
                          });

            AddSignInAgainHandlers(_handlers);
            AddScheduledHandler(_handlers);
            AddUpdateHandler(_handlers);
            AddMemoryHandler(_handlers);
            AddChatHandlers(_handlers);
        }

        private void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            _handlers.Attach();

            UpdateSignInAgainInfoBar();
            UpdateChatNavItem();
            UpdateProfileNavItem();
        }

        private async void LoadSitemapItems()
        {
            try
            {
                SetSitemapLoadingIndicator(true);

                var sitemapItems = await SitemapService.LoadSearchItemsAsync();
                var staticItems = SearchCatalog.GetStaticItems();
                List<SearchItem> combined = new List<SearchItem>(staticItems.Length + sitemapItems.Count);
                combined.AddRange(staticItems);
                combined.AddRange(sitemapItems);
                _allSearchItems = combined;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: Failed to load sitemap items", ex);
            }
            finally
            {
                SetSitemapLoadingIndicator(false);
            }
        }

        private void SetSitemapLoadingIndicator(bool active)
        {
            if (LoadingIndicator == null) return;

            if (PhoneStatusBar.ShowsBusy)
            {
                PhoneStatusBar.SetBusy(LoadingIndicator, active);
                return;
            }

            LoadingIndicator.IsIndeterminate = active;
            LoadingIndicator.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MainPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _handlers.Detach();

            _searchDebounce.Cancel();
        }
    }
}
