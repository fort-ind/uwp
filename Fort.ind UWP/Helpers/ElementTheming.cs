using System.Runtime.CompilerServices;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    internal static class ElementTheming
    {
        public static ElementTheme ThemeNow(this FrameworkElement element)
        {
            if (ApiContracts.Has1709) return ReadActualTheme(element);

            for (DependencyObject current = element; current != null; current = VisualTreeHelper.GetParent(current))
            {
                var themed = current as FrameworkElement;
                if (themed != null && themed.RequestedTheme != ElementTheme.Default) return themed.RequestedTheme;
            }

            var root = Window.Current?.Content as FrameworkElement;
            if (root != null && root.RequestedTheme != ElementTheme.Default) return root.RequestedTheme;

            return Application.Current.RequestedTheme == ApplicationTheme.Dark ? ElementTheme.Dark : ElementTheme.Light;
        }

        public static void AddThemeChanged(this FrameworkElement element, TypedEventHandler<FrameworkElement, object> handler)
        {
            if (ApiContracts.Has1709) HookActualTheme(element, handler);
        }

        public static void RemoveThemeChanged(this FrameworkElement element, TypedEventHandler<FrameworkElement, object> handler)
        {
            if (ApiContracts.Has1709) UnhookActualTheme(element, handler);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ElementTheme ReadActualTheme(FrameworkElement element)
        {
            return element.ActualTheme;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void HookActualTheme(FrameworkElement element, TypedEventHandler<FrameworkElement, object> handler)
        {
            element.ActualThemeChanged += handler;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UnhookActualTheme(FrameworkElement element, TypedEventHandler<FrameworkElement, object> handler)
        {
            element.ActualThemeChanged -= handler;
        }
    }
}
