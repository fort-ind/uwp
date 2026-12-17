using System;

namespace Fort.ind_UWP
{
    public static class UpdateText
    {
        public static string ForVersion(Version version)
        {
            return version == null ? "" : $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";
        }

        public static string Title(UpdateInstallState state)
        {
            switch (state.Phase)
            {
                case UpdateInstallPhase.Downloading:
                case UpdateInstallPhase.Preparing:
                    return LocalizedStrings.Get("UpdateDownloadingTitle");
                case UpdateInstallPhase.Ready:
                    return LocalizedStrings.Get("UpdateReadyTitle");
                case UpdateInstallPhase.Installing:
                    return LocalizedStrings.Get("UpdateInstallingTitle");
                case UpdateInstallPhase.Failed:
                    return LocalizedStrings.Get("UpdateFailedTitle");
                default:
                    return "";
            }
        }

        public static string Status(UpdateInstallState state)
        {
            switch (state.Phase)
            {
                case UpdateInstallPhase.Downloading:
                    if (state.IsWaiting) return LocalizedStrings.Get("UpdateWaitingMessage");
                    return state.Version == null
                        ? LocalizedStrings.Get("UpdateStartingMessage")
                        : LocalizedStrings.Format("UpdateDownloadingMessageFormat", ForVersion(state.Version), state.Percent);
                case UpdateInstallPhase.Preparing:
                    return LocalizedStrings.Get("UpdatePreparingMessage");
                case UpdateInstallPhase.Ready:
                    return LocalizedStrings.Format("UpdateReadyMessageFormat", ForVersion(state.Version));
                case UpdateInstallPhase.Installing:
                    return LocalizedStrings.Get("UpdateInstallingMessage");
                case UpdateInstallPhase.Failed:
                    return Failure(state.Failure);
                default:
                    return "";
            }
        }

        public static string Action(UpdateInstallState state)
        {
            if (state.CanCancel) return LocalizedStrings.Get("UpdateActionCancel");
            if (state.Phase == UpdateInstallPhase.Ready) return LocalizedStrings.Get("UpdateActionRestart");
            if (state.NeedsReleasePage) return LocalizedStrings.Get("UpdateActionReleasePage");

            return state.Phase == UpdateInstallPhase.Failed
                ? LocalizedStrings.Get("UpdateActionRetry")
                : LocalizedStrings.Get("UpdateActionDownload");
        }

        private static string Failure(UpdateInstallFailure failure)
        {
            switch (failure)
            {
                case UpdateInstallFailure.Download:
                    return LocalizedStrings.Get("UpdateFailedDownloadMessage");
                case UpdateInstallFailure.Damaged:
                    return LocalizedStrings.Get("UpdateFailedDamagedMessage");
                case UpdateInstallFailure.NoPackage:
                    return LocalizedStrings.Get("UpdateFailedNoPackageMessage");
                case UpdateInstallFailure.WrongBuild:
                    return LocalizedStrings.Get("UpdateFailedWrongBuildMessage");
                case UpdateInstallFailure.Certificate:
                    return LocalizedStrings.Get("UpdateFailedCertificateMessage");
                default:
                    return LocalizedStrings.Get("UpdateFailedInstallMessage");
            }
        }
    }
}
