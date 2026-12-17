using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    internal static class KeyboardRoom
    {
        public static bool IsChanging { get; private set; }

        public static void Make(Grid host, double height)
        {
            IsChanging = true;
            try
            {
                host.Padding = new Thickness(0, 0, 0, height);
                host.UpdateLayout();
            }
            finally
            {
                IsChanging = false;
            }
        }
    }
}
