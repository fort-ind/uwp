using System;

namespace Fort.ind_UWP
{
    public enum UpdateInstallPhase
    {
        Idle,
        Downloading,
        Preparing,
        Ready,
        Installing,
        Failed
    }

    public enum UpdateInstallFailure
    {
        None,
        Download,
        Damaged,
        NoPackage,
        WrongBuild,
        Certificate,
        Install
    }

    public sealed class UpdateInstallState
    {
        private const int FacilityMask = unchecked((int)0xFFFF0000);

        private const int CertificateFacility = unchecked((int)0x800B0000);

        private const string CertificateErrorPrefix = "0x800B";

        public static readonly TimeSpan LongestInstall = TimeSpan.FromMinutes(5);

        private UpdateInstallState(UpdateInstallPhase phase, Version version, int percent, bool isWaiting, UpdateInstallFailure failure)
        {
            Phase = phase;
            Version = version;
            Percent = percent;
            IsWaiting = isWaiting;
            Failure = failure;
        }

        public static readonly UpdateInstallState Idle =
            new UpdateInstallState(UpdateInstallPhase.Idle, null, 0, false, UpdateInstallFailure.None);

        public static readonly UpdateInstallState Manual =
            new UpdateInstallState(UpdateInstallPhase.Idle, null, 0, false, UpdateInstallFailure.None) { IsManual = true };

        public UpdateInstallPhase Phase { get; private set; }

        public bool IsManual { get; private set; }

        public Version Version { get; private set; }

        public int Percent { get; private set; }

        public bool IsWaiting { get; private set; }

        public UpdateInstallFailure Failure { get; private set; }

        public bool IsBusy
        {
            get
            {
                return Phase == UpdateInstallPhase.Downloading ||
                       Phase == UpdateInstallPhase.Preparing ||
                       Phase == UpdateInstallPhase.Installing;
            }
        }

        public bool CanStartDownload
        {
            get { return Phase == UpdateInstallPhase.Idle || Phase == UpdateInstallPhase.Failed; }
        }

        public bool CanCancel
        {
            get { return Phase == UpdateInstallPhase.Downloading || Phase == UpdateInstallPhase.Preparing; }
        }

        public bool IsWorthRetrying
        {
            get { return Failure == UpdateInstallFailure.Download || Failure == UpdateInstallFailure.Damaged; }
        }

        public bool NeedsReleasePage
        {
            get { return IsManual || (Phase == UpdateInstallPhase.Failed && !IsWorthRetrying); }
        }

        public bool HasKnownProgress
        {
            get { return Phase == UpdateInstallPhase.Downloading && Version != null && !IsWaiting; }
        }

        public bool IsSameAs(UpdateInstallState other)
        {
            return other != null &&
                   Phase == other.Phase &&
                   IsManual == other.IsManual &&
                   Percent == other.Percent &&
                   IsWaiting == other.IsWaiting &&
                   Failure == other.Failure &&
                   Equals(Version, other.Version);
        }

        public static UpdateInstallState Downloading(Version version, int percent, bool isWaiting)
        {
            return new UpdateInstallState(UpdateInstallPhase.Downloading, version, Math.Max(0, Math.Min(100, percent)),
                                          isWaiting, UpdateInstallFailure.None);
        }

        public static UpdateInstallState Preparing(Version version)
        {
            return new UpdateInstallState(UpdateInstallPhase.Preparing, version, 100, false, UpdateInstallFailure.None);
        }

        public static UpdateInstallState Ready(Version version)
        {
            return new UpdateInstallState(UpdateInstallPhase.Ready, version, 100, false, UpdateInstallFailure.None);
        }

        public static UpdateInstallState Installing(Version version)
        {
            return new UpdateInstallState(UpdateInstallPhase.Installing, version, 100, false, UpdateInstallFailure.None);
        }

        public static UpdateInstallState Failed(Version version, UpdateInstallFailure failure)
        {
            return new UpdateInstallState(UpdateInstallPhase.Failed, version, 0, false, failure);
        }

        public static UpdateInstallFailure FailureFromDeployment(int result, string details)
        {
            var isCertificateProblem = (result & FacilityMask) == CertificateFacility ||
                                       (details ?? "").IndexOf(CertificateErrorPrefix, StringComparison.OrdinalIgnoreCase) >= 0;

            return isCertificateProblem ? UpdateInstallFailure.Certificate : UpdateInstallFailure.Install;
        }

        public static TimeSpan InstallTimeLeft(DateTimeOffset? started, DateTimeOffset now)
        {
            if (!started.HasValue || started.Value > now) return TimeSpan.Zero;

            var left = LongestInstall - (now - started.Value);
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        public static int PercentOf(ulong received, ulong total, long expected)
        {
            var whole = total > 0 ? total : (ulong)Math.Max(0, expected);
            if (whole == 0) return 0;

            return (int)Math.Min(100, received * 100 / whole);
        }
    }
}
