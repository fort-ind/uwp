using System;
using System.Runtime.CompilerServices;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    public static class HoverReveal
    {
        private const string NormalState = "Normal";

        public static readonly DependencyProperty StateProperty =
            DependencyProperty.RegisterAttached("State", typeof(string), typeof(HoverReveal),
                                                new PropertyMetadata(NormalState, OnStateChanged));

        public static string GetState(UIElement element)
        {
            return (string)element.GetValue(StateProperty);
        }

        public static void SetState(UIElement element, string value)
        {
            element.SetValue(StateProperty, value);
        }

        private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var element = d as UIElement;
            if (element != null && ApiContracts.Has1709) Apply(element, e.NewValue as string);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Apply(UIElement element, string name)
        {
            RevealBrushState state;
            if (!Enum.TryParse(name, out state)) state = RevealBrushState.Normal;

            RevealBrush.SetState(element, state);
        }
    }
}
