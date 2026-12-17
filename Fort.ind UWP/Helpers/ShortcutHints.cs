using System.Runtime.CompilerServices;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    internal static class ShortcutHints
    {
        public static void Hide(UIElement element)
        {
            if (ApiContracts.Has1803) HideTips(element);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void HideTips(UIElement element)
        {
            element.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        }
    }
}
