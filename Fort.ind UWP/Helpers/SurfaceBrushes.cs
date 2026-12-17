using System.Runtime.CompilerServices;
using Windows.UI;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    internal static class SurfaceBrushes
    {
        public static Brush CreateWindowSurface()
        {
            return ApiContracts.Has1709 ? CreateAcrylic(true) : new SolidColorBrush();
        }

        public static Brush CreateInAppSurface()
        {
            return ApiContracts.Has1709 ? CreateAcrylic(false) : new SolidColorBrush();
        }

        public static bool CanPaint(Brush brush)
        {
            return ApiContracts.Has1709 ? IsAcrylic(brush) : brush is SolidColorBrush;
        }

        public static void Paint(Brush brush, Color tint, double opacity)
        {
            if (ApiContracts.Has1709)
            {
                PaintAcrylic(brush, tint, opacity);
                return;
            }

            var solid = brush as SolidColorBrush;
            if (solid != null) solid.Color = tint;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Brush CreateAcrylic(bool overWindow)
        {
            return new AcrylicBrush()
            {
                BackgroundSource = overWindow ? AcrylicBackgroundSource.HostBackdrop : AcrylicBackgroundSource.Backdrop
            };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsAcrylic(Brush brush)
        {
            return brush is AcrylicBrush;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PaintAcrylic(Brush brush, Color tint, double opacity)
        {
            var acrylic = brush as AcrylicBrush;
            if (acrylic == null) return;

            acrylic.TintColor = tint;
            acrylic.TintOpacity = opacity;
            acrylic.FallbackColor = tint;
            acrylic.AlwaysUseFallback = opacity >= 1.0;
        }
    }
}
