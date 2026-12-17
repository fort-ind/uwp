using System;
using Windows.UI.Xaml;

namespace Fort.ind_UWP
{
    internal static class WindowFit
    {
        public static double Width(double preferred, double surroundings)
        {
            return Math.Max(0, Math.Min(preferred, Window.Current.Bounds.Width - surroundings));
        }
    }
}
