using System;
using System.Diagnostics;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed partial class MainPage : Page
    {
        private Version _offeredUpdate;

        private Version _installedUpdate;

        private UpdateInstallPhase _shownUpdatePhase;

        private void AddUpdateHandler(EventHookups handlers)
        {
            handlers.Add(() => UpdateInstallService.Changed += OnUpdateInstallChanged,
                         () => UpdateInstallService.Changed -= OnUpdateInstallChanged);
        }

        private void OnUpdateInstallChanged(object sender, EventArgs e)
        {
            Dispatcher.RunGuarded("MainPage: could not show how the update is going", RefreshUpdateInfoBar);
        }

        private async void OfferUpdateIfAvailable()
        {
            try
            {
                _installedUpdate = await UpdateInstallService.RestoreAsync();
                if (_installedUpdate == null)
                {
                    _offeredUpdate = await UpdateService.GetUpdateToOfferAsync();

                    var state = UpdateInstallService.State;
                    if (state.Phase == UpdateInstallPhase.Ready && _offeredUpdate != null && _offeredUpdate > state.Version)
                    {
                        await UpdateInstallService.DiscardAsync();
                    }
                }

                var shown = RenderUpdateInfoBar(UpdateInstallService.State);
                if (UpdateInfoBar != null) UpdateInfoBar.IsOpen = shown;
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: update check failed", ex);
            }
        }

        private void RefreshUpdateInfoBar()
        {
            var state = UpdateInstallService.State;
            var phaseChanged = state.Phase != _shownUpdatePhase;

            if (!RenderUpdateInfoBar(state))
            {
                if (UpdateInfoBar != null) UpdateInfoBar.IsOpen = false;
                return;
            }

            if (!phaseChanged) return;

            if (UpdateInfoBar.IsOpen)
            {
                AutomationHelper.AnnounceStatus(UpdateInfoBar, UpdateInfoBar.Message, "UpdateInstall");
            }
            else if ((state.Phase == UpdateInstallPhase.Ready || state.Phase == UpdateInstallPhase.Failed) &&
                     !(ContentFrame.Content is SettingsAboutPage))
            {
                UpdateInfoBar.IsOpen = true;
            }
        }

        private bool RenderUpdateInfoBar(UpdateInstallState state)
        {
            _shownUpdatePhase = state.Phase;

            if (UpdateInfoBar == null)
            {
                if (state.Phase == UpdateInstallPhase.Idle && _installedUpdate == null && _offeredUpdate == null) return false;
                FindName(nameof(UpdateInfoBar));
            }

            UpdateProgressBar.Visibility = state.IsBusy ? Visibility.Visible : Visibility.Collapsed;
            UpdateProgressBar.IsIndeterminate = state.IsBusy && !state.HasKnownProgress;
            UpdateProgressBar.Value = state.Percent;
            UpdateActionButton.Visibility = state.Phase == UpdateInstallPhase.Installing ? Visibility.Collapsed : Visibility.Visible;

            if (state.Phase != UpdateInstallPhase.Idle)
            {
                _installedUpdate = null;
                ShowUpdateKind(state.Phase != UpdateInstallPhase.Failed && UpdateService.IsMajorUpgrade(state.Version ?? _offeredUpdate));
                UpdateInfoBar.Severity = state.Phase == UpdateInstallPhase.Failed
                    ? Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error
                    : Microsoft.UI.Xaml.Controls.InfoBarSeverity.Informational;
                UpdateInfoBar.Title = UpdateText.Title(state);
                UpdateInfoBar.Message = UpdateText.Status(state);
                UpdateActionButton.Content = UpdateText.Action(state);
                return true;
            }

            if (_installedUpdate != null)
            {
                ShowUpdateKind(false);
                UpdateInfoBar.Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Success;
                UpdateInfoBar.Title = LocalizedStrings.Get("UpdateInstalledTitle");
                UpdateInfoBar.Message = LocalizedStrings.Format("UpdateInstalledMessageFormat", UpdateText.ForVersion(_installedUpdate));
                UpdateActionButton.Content = LocalizedStrings.Get("UpdateActionWhatsNew");
                return true;
            }

            if (_offeredUpdate == null) return false;

            var isMajor = UpdateService.IsMajorUpgrade(_offeredUpdate);
            ShowUpdateKind(isMajor);
            UpdateInfoBar.Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Informational;
            UpdateInfoBar.Title = LocalizedStrings.Get(isMajor ? "UpdateMajorTitle" : "UpdateInfoBar/Title");
            UpdateInfoBar.Message = LocalizedStrings.Format(isMajor ? "UpdateMajorMessageFormat" : "UpdateAvailableMessageFormat",
                                                            UpdateText.ForVersion(_offeredUpdate));
            UpdateActionButton.Content = UpdateText.Action(state);
            return true;
        }

        private void ShowUpdateKind(bool isMajor)
        {
            var state = isMajor ? "MajorUpdateState" : "RegularUpdateState";
            if (!VisualStateManager.GoToState(this, state, false))
            {
                Debug.WriteLine($"MainPage: could not enter {state}");
            }
        }

        private void UpdateInfoBar_CloseButtonClick(Microsoft.UI.Xaml.Controls.InfoBar sender, object args)
        {
            if (UpdateInstallService.State.Phase == UpdateInstallPhase.Idle)
            {
                UpdateService.Dismiss(_offeredUpdate);
                _offeredUpdate = null;
            }

            _installedUpdate = null;
        }

        private async void UpdateActionButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var state = UpdateInstallService.State;

                if (state.CanCancel)
                {
                    UpdateInstallService.CancelDownload();
                }
                else if (state.Phase == UpdateInstallPhase.Ready)
                {
                    if (!HoldForUnsavedChanges(InstallUpdate)) InstallUpdate();
                }
                else if (state.NeedsReleasePage || _installedUpdate != null)
                {
                    await WebLauncher.LaunchAsync(UpdateService.LatestReleasePageUrl);
                }
                else
                {
                    await UpdateInstallService.DownloadAsync();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: the update button failed", ex);
            }
        }

        private async void InstallUpdate()
        {
            try
            {
                await UpdateInstallService.InstallAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("MainPage: could not start installing the update", ex);
            }
        }
    }
}
