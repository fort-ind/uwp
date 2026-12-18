using System;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;

namespace Fort.ind_UWP
{
    internal static class DeeperNavigation
    {
        public static bool NavigateDeeper(this Frame frame, Type pageType, object parameter = null)
        {
            return frame.Navigate(pageType, parameter, new DrillInNavigationTransitionInfo());
        }
    }
}
