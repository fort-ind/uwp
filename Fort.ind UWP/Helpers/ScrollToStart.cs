using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal static class ScrollToStart
    {
        private const double AnimatedViewports = 4;

        public static void Of(DependencyObject root)
        {
            if (root == null) return;

            try
            {
                var scroller = root as ScrollViewer ?? VisualTreeSearch.FindDescendant<ScrollViewer>(root);
                if (scroller == null || scroller.VerticalOffset <= 0) return;

                var isFar = scroller.VerticalOffset > scroller.ViewportHeight * AnimatedViewports;
                scroller.ChangeView(null, 0, null, isFar);
            }
            catch (Exception ex)
            {
                AppLog.Error("ScrollToStart: could not scroll back to the top", ex);
            }
        }
    }
}
