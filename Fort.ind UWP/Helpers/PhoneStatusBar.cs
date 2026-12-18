using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Windows.Foundation.Metadata;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Fort.ind_UWP
{
    internal static class PhoneStatusBar
    {
        private static readonly HashSet<object> s_busy = new HashSet<object>();

        public static bool ShowsBusy { get; } =
            DeviceKind.IsPhone && ApiInformation.IsTypePresent("Windows.UI.ViewManagement.StatusBar");

        public static void SetBusy(object owner, bool busy)
        {
            if (!ShowsBusy || owner == null) return;

            var wasBusy = s_busy.Count > 0;
            if (busy) s_busy.Add(owner);
            else s_busy.Remove(owner);

            var isBusy = s_busy.Count > 0;
            if (isBusy == wasBusy) return;

            try
            {
                ApplyBusy(isBusy);
            }
            catch (Exception ex)
            {
                AppLog.Error("PhoneStatusBar: could not show that the app is busy", ex);
            }
        }

        public static void Paint(Color surface, bool isDark, bool highContrast)
        {
            if (!DeviceKind.IsPhone) return;

            try
            {
                Apply(surface, isDark, highContrast);
            }
            catch (Exception ex)
            {
                AppLog.Error("PhoneStatusBar: could not paint the status bar", ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyBusy(bool busy)
        {
            var indicator = StatusBar.GetForCurrentView().ProgressIndicator;
            indicator.ProgressValue = null;

            var ignored = busy ? indicator.ShowAsync() : indicator.HideAsync();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Apply(Color surface, bool isDark, bool highContrast)
        {
            var bar = StatusBar.GetForCurrentView();
            if (highContrast)
            {
                bar.BackgroundOpacity = 0;
                bar.BackgroundColor = null;
                bar.ForegroundColor = null;
                return;
            }

            bar.BackgroundColor = surface;
            bar.BackgroundOpacity = 1;
            bar.ForegroundColor = isDark ? Colors.White : Colors.Black;
        }
    }
}
