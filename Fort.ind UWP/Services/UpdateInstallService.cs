using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.Management.Deployment;
using Windows.Networking.BackgroundTransfer;
using Windows.Storage;
using Windows.System;

namespace Fort.ind_UWP
{
    public static class UpdateInstallService
    {
        private const string DownloadFileName = "update.zip";

        private static readonly object s_lock = new object();

        private static readonly SemaphoreSlim s_gate = new SemaphoreSlim(1, 1);

        private static UpdateInstallState s_state = DeviceKind.IsPhone ? UpdateInstallState.Manual : UpdateInstallState.Idle;

        private static CancellationTokenSource s_cancel;

        private static UpdatePackage s_package;

        private static bool s_restored;

        public static event EventHandler Changed;

        public static UpdateInstallState State
        {
            get { lock (s_lock) return s_state; }
        }

        private static string FolderPath
        {
            get { return PathJoin.Of(ApplicationData.Current.LocalCacheFolder.Path, AppConstants.UpdateFolderName); }
        }

        public static async Task<Version> RestoreAsync()
        {
            if (State.IsManual) return null;

            await s_gate.WaitAsync();
            try
            {
                if (s_restored) return null;
                s_restored = true;

                var installing = UpdateService.ReadVersionSetting(AppConstants.SettingUpdateInstallingVersion);
                var ready = UpdateService.ReadVersionSetting(AppConstants.SettingUpdateReadyVersion);
                var folder = FolderPath;

                if (installing == null && ready == null && !Directory.Exists(folder)) return null;

                AppSettings.Remove(AppConstants.SettingUpdateInstallingVersion);
                await CancelLeftoverDownloadsAsync();

                var installed = UpdateService.InstalledVersion();
                if (installing != null)
                {
                    await ClearAsync();
                    if (installed != null && installed >= installing) return installed;

                    AppLog.Warning($"UpdateInstallService: {installing} was being installed, but this is still {installed}");
                    TryMove(state => state.CanStartDownload, UpdateInstallState.Failed(installing, UpdateInstallFailure.Install));
                    return null;
                }

                if (ready != null)
                {
                    var package = await Task.Run(() => UpdatePackage.Open(folder));
                    if (CanOffer(package))
                    {
                        s_package = package;
                        TryMove(state => state.CanStartDownload, UpdateInstallState.Ready(package.Version));
                        return null;
                    }
                }

                await ClearAsync();
                return null;
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: could not pick up where the last update left off", ex);
                await ClearAsync();
                return null;
            }
            finally
            {
                s_gate.Release();
            }
        }

        public static async Task DownloadAsync()
        {
            if (State.IsManual) return;

            if (!TryMove(state => state.CanStartDownload, UpdateInstallState.Downloading(null, 0, false))) return;

            using (var cancel = new CancellationTokenSource())
            {
                lock (s_lock) s_cancel = cancel;

                UpdateInstallState outcome;
                await s_gate.WaitAsync();
                try
                {
                    var package = await DownloadPackageAsync(cancel.Token);
                    s_package = package;
                    AppSettings.Write(AppConstants.SettingUpdateReadyVersion, package.Version.ToString());
                    outcome = UpdateInstallState.Ready(package.Version);
                }
                catch (OperationCanceledException)
                {
                    await ClearAsync();
                    outcome = UpdateInstallState.Idle;
                }
                catch (UpdatePackageException ex)
                {
                    AppLog.Error("UpdateInstallService: the downloaded update was refused", ex);
                    await ClearAsync();
                    outcome = UpdateInstallState.Failed(State.Version, ex.Failure);
                }
                catch (Exception ex)
                {
                    AppLog.Error("UpdateInstallService: the update download failed", ex);
                    await ClearAsync();
                    outcome = UpdateInstallState.Failed(State.Version, UpdateInstallFailure.Download);
                }
                finally
                {
                    lock (s_lock) s_cancel = null;
                    s_gate.Release();
                }

                TryMove(state => state.CanCancel, outcome);
            }
        }

        public static void CancelDownload()
        {
            CancellationTokenSource cancel;
            lock (s_lock) cancel = s_cancel;

            try
            {
                cancel?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                Debug.WriteLine("UpdateInstallService: the download had already ended");
            }
        }

        public static void ForgetFailure()
        {
            TryMove(state => state.Phase == UpdateInstallPhase.Failed, UpdateInstallState.Idle);
        }

        public static async Task DiscardAsync()
        {
            await s_gate.WaitAsync();
            try
            {
                if (!TryMove(state => state.Phase == UpdateInstallPhase.Ready, UpdateInstallState.Idle)) return;

                await ClearAsync();
            }
            finally
            {
                s_gate.Release();
            }
        }

        public static async Task InstallAsync()
        {
            var version = State.Version;
            if (!TryMove(state => state.Phase == UpdateInstallPhase.Ready, UpdateInstallState.Installing(version))) return;

            await s_gate.WaitAsync();
            try
            {
                var package = s_package;
                if (!IsUpgrade(package))
                {
                    AppLog.Warning("UpdateInstallService: refused to install a package from another build");
                    await ClearAsync();
                    Move(UpdateInstallState.Failed(version, UpdateInstallFailure.WrongBuild));
                    return;
                }

                await SaveDraftsAsync();

                AppSettings.Write(AppConstants.SettingUpdateInstallingVersion, package.Version.ToString());

                var failure = await DeployAsync(package);
                if (failure == UpdateInstallFailure.None)
                {
                    AppLog.Warning("UpdateInstallService: the update is in, but Windows left this copy running");
                    await AppRestart.RequestAsync();
                    return;
                }

                AppSettings.Remove(AppConstants.SettingUpdateInstallingVersion);
                await ClearAsync();
                Move(UpdateInstallState.Failed(version, failure));
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: the update could not be installed", ex);
                AppSettings.Remove(AppConstants.SettingUpdateInstallingVersion);
                Move(UpdateInstallState.Failed(version, UpdateInstallFailure.Install));
            }
            finally
            {
                s_gate.Release();
            }
        }

        private static async Task<UpdatePackage> DownloadPackageAsync(CancellationToken token)
        {
            var release = await UpdateService.FetchLatestReleaseAsync();
            token.ThrowIfCancellationRequested();
            if (release == null)
            {
                throw new UpdatePackageException(UpdateInstallFailure.Download, "the latest release could not be read");
            }

            var architecture = ArchitectureName();
            var asset = release.PackageFor(architecture);
            if (asset == null)
            {
                throw new UpdatePackageException(UpdateInstallFailure.NoPackage, $"{release.Version} has no {architecture} zip");
            }

            await CancelLeftoverDownloadsAsync();

            var folder = await ApplicationData.Current.LocalCacheFolder.CreateFolderAsync(AppConstants.UpdateFolderName,
                                                                                         CreationCollisionOption.ReplaceExisting);
            var file = await folder.CreateFileAsync(DownloadFileName, CreationCollisionOption.ReplaceExisting);

            var version = release.Version;
            PublishProgress(version, 0, false);

            var downloader = new BackgroundDownloader { TransferGroup = TransferGroup() };
            downloader.SetRequestHeader("User-Agent", AppConstants.UserAgent);

            var operation = downloader.CreateDownload(WebLauncher.TryCreateFetchUri(asset.Url), file);
            await operation.StartAsync().AsTask(token, new Progress<DownloadOperation>(current =>
            {
                var progress = current.Progress;
                PublishProgress(version,
                                UpdateInstallState.PercentOf(progress.BytesReceived, progress.TotalBytesToReceive, asset.Size),
                                IsWaiting(progress.Status));
            }));

            TryMove(state => state.CanCancel, UpdateInstallState.Preparing(version));

            var zipPath = file.Path;
            var folderPath = folder.Path;
            var package = await Task.Run(() =>
            {
                UpdatePackage.Verify(zipPath, asset.Size, asset.Digest);
                token.ThrowIfCancellationRequested();

                var unpacked = UpdatePackage.Unpack(zipPath, folderPath, architecture, token);
                File.Delete(zipPath);
                return unpacked;
            }, token);

            if (!CanOffer(package))
            {
                throw new UpdatePackageException(UpdateInstallFailure.WrongBuild,
                                                 $"{package.Name} {package.Version} {package.Architecture} by {package.Publisher} does not update this copy");
            }

            return package;
        }

        private static async Task<UpdateInstallFailure> DeployAsync(UpdatePackage package)
        {
            var operation = new PackageManager().AddPackageAsync(new Uri(package.MainPath),
                                                                 package.DependencyPaths.Select(path => new Uri(path)).ToList(),
                                                                 DeploymentOptions.ForceApplicationShutdown);
            try
            {
                await operation;
                return UpdateInstallFailure.None;
            }
            catch (Exception ex)
            {
                var details = DeploymentErrorText(operation);
                AppLog.Error("UpdateInstallService: Windows refused the update - " + details, ex);
                return UpdateInstallState.FailureFromDeployment(ex.HResult, details);
            }
        }

        private static string DeploymentErrorText(IAsyncOperationWithProgress<DeploymentResult, DeploymentProgress> operation)
        {
            try
            {
                return operation.GetResults().ErrorText;
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: Windows gave no details about the refusal", ex);
                return "";
            }
        }

        private static bool CanOffer(UpdatePackage package)
        {
            return IsUpgrade(package) || UpdateService.IsDevelopmentCopy;
        }

        private static bool IsUpgrade(UpdatePackage package)
        {
            if (package == null) return false;

            var id = Package.Current.Id;
            return package.Upgrades(id.Name, id.Publisher, ArchitectureName(), UpdateService.InstalledVersion());
        }

        private static string ArchitectureName()
        {
            switch (Package.Current.Id.Architecture)
            {
                case ProcessorArchitecture.X86: return "x86";
                case ProcessorArchitecture.X64: return "x64";
                case ProcessorArchitecture.Arm: return "arm";
                case ProcessorArchitecture.Arm64: return "arm64";
                default: return "";
            }
        }

        private static bool IsWaiting(BackgroundTransferStatus status)
        {
            return status == BackgroundTransferStatus.PausedNoNetwork ||
                   status == BackgroundTransferStatus.PausedCostedNetwork ||
                   status == BackgroundTransferStatus.PausedSystemPolicy;
        }

        private static BackgroundTransferGroup TransferGroup()
        {
            return BackgroundTransferGroup.CreateGroup(AppConstants.UpdateTransferGroupName);
        }

        private static async Task CancelLeftoverDownloadsAsync()
        {
            try
            {
                foreach (var download in await BackgroundDownloader.GetCurrentDownloadsForTransferGroupAsync(TransferGroup()))
                {
                    await CancelAsync(download);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: could not look for leftover downloads", ex);
            }
        }

        private static async Task CancelAsync(DownloadOperation download)
        {
            try
            {
                var attached = download.AttachAsync();
                attached.Cancel();
                await attached;
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("UpdateInstallService: cancelled a leftover download");
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: a leftover download had already failed", ex);
            }
        }

        private static async Task SaveDraftsAsync()
        {
            try
            {
                await SocialDraftService.FlushAsync();
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: could not save the drafts before updating", ex);
            }
        }

        private static async Task ClearAsync()
        {
            s_package = null;
            AppSettings.Remove(AppConstants.SettingUpdateReadyVersion);

            try
            {
                var folder = await ApplicationData.Current.LocalCacheFolder.TryGetItemAsync(AppConstants.UpdateFolderName);
                if (folder != null) await folder.DeleteAsync(StorageDeleteOption.PermanentDelete);
            }
            catch (Exception ex)
            {
                AppLog.Error("UpdateInstallService: could not delete the downloaded update", ex);
            }
        }

        private static void PublishProgress(Version version, int percent, bool isWaiting)
        {
            TryMove(state => state.Phase == UpdateInstallPhase.Downloading, UpdateInstallState.Downloading(version, percent, isWaiting));
        }

        private static void Move(UpdateInstallState next)
        {
            TryMove(state => true, next);
        }

        private static bool TryMove(Func<UpdateInstallState, bool> allowed, UpdateInstallState next)
        {
            lock (s_lock)
            {
                if (!allowed(s_state)) return false;
                if (s_state.IsSameAs(next)) return true;

                s_state = next;
            }

            Changed?.Invoke(null, EventArgs.Empty);
            return true;
        }
    }
}
