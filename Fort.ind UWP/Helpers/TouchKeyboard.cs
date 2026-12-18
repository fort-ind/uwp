using System;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Fort.ind_UWP
{
    public static class TouchKeyboard
    {
        public static readonly DependencyProperty IsSearchProperty =
            DependencyProperty.RegisterAttached("IsSearch", typeof(bool), typeof(TouchKeyboard), new PropertyMetadata(false, OnIsSearchChanged));

        public static bool GetIsSearch(AutoSuggestBox box)
        {
            return (bool)box.GetValue(IsSearchProperty);
        }

        public static void SetIsSearch(AutoSuggestBox box, bool value)
        {
            box.SetValue(IsSearchProperty, value);
        }

        internal static void Show()
        {
            if (!DeviceKind.IsPhone) return;

            try
            {
                InputPane.GetForCurrentView().TryShow();
            }
            catch (Exception ex)
            {
                AppLog.Error("TouchKeyboard: could not show the keyboard", ex);
            }
        }

        private static void OnIsSearchChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = d as AutoSuggestBox;
            if (box == null) return;

            box.Loaded -= Box_Loaded;
            if ((bool)e.NewValue) box.Loaded += Box_Loaded;
        }

        private static void Box_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var textBox = VisualTreeSearch.FindDescendant<TextBox>((AutoSuggestBox)sender);
                if (textBox == null) return;

                var scope = new InputScope();
                scope.Names.Add(new InputScopeName(InputScopeNameValue.Search));
                textBox.InputScope = scope;
            }
            catch (Exception ex)
            {
                AppLog.Error("TouchKeyboard: could not ask for the search keyboard", ex);
            }
        }
    }
}
