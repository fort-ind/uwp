using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal static class SettingsSectionReveal
    {
        public static void Reveal(Control region, FrameworkElement section)
        {
            if (section == null) return;

            try
            {
                if (region != null) region.Focus(FocusState.Programmatic);

                var options = new BringIntoViewOptions { AnimationDesired = true };
                if (ApiContracts.Has1803) options.VerticalAlignmentRatio = 0;
                section.StartBringIntoView(options);
            }
            catch (Exception ex)
            {
                AppLog.Error("SettingsSectionReveal: could not reveal the section", ex);
            }
        }
    }
}
