using System;
using Windows.System.Profile;

namespace Fort.ind_UWP
{
    internal static class DeviceKind
    {
        public static bool IsPhone { get; } =
            string.Equals(AnalyticsInfo.VersionInfo.DeviceFamily, "Windows.Mobile", StringComparison.Ordinal);
    }
}
