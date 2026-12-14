using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed class SocialNameLine : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            var children = Children;
            var count = children.Count;
            var unbounded = new Size(double.PositiveInfinity, availableSize.Height);
            double total = 0;

            for (var i = 0; i < count; i++)
            {
                children[i].Measure(unbounded);
                total += children[i].DesiredSize.Width;
            }

            var excess = total - availableSize.Width;
            if (count > 0 && excess > 0)
            {
                excess = Shrink(children[count - 1], excess, availableSize.Height);
                if (count > 1) Shrink(children[0], excess, availableSize.Height);
            }

            double width = 0;
            double height = 0;
            for (var i = 0; i < count; i++)
            {
                var desired = children[i].DesiredSize;
                width += desired.Width;
                height = Math.Max(height, desired.Height);
            }

            return new Size(Math.Min(width, availableSize.Width), height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double x = 0;
            foreach (var child in Children)
            {
                var width = Math.Max(0, Math.Min(child.DesiredSize.Width, finalSize.Width - x));
                child.Arrange(new Rect(x, 0, width, finalSize.Height));
                x += width;
            }

            return finalSize;
        }

        private static double Shrink(UIElement child, double excess, double height)
        {
            var natural = child.DesiredSize.Width;
            if (excess <= 0 || natural <= 0) return excess;

            child.Measure(new Size(Math.Max(0, natural - excess), height));
            return excess - (natural - child.DesiredSize.Width);
        }
    }
}
