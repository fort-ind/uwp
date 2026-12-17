using System;
using System.Runtime.CompilerServices;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Fort.ind_UWP
{
    internal static class PhoneStatusBar
    {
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
