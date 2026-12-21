using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public sealed class SocialNameLine : Panel
    {
        private const double MinimumHandleWidth = 40;

        private const double NameShare = 0.5;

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
                excess = ShrinkOrHide(children[count - 1], excess, availableSize.Height, count > 1 ? MinimumHandleWidth : 0);
                for (var i = 0; i < count - 1; i++)
                {
                    excess = ShrinkTo(children[i], excess, availableSize.Height, i == 0 ? availableSize.Width * NameShare : 0);
                }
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

        private static double ShrinkTo(UIElement child, double excess, double height, double minimum)
        {
            var natural = child.DesiredSize.Width;
            if (excess <= 0 || natural <= minimum) return excess;

            child.Measure(new Size(Math.Max(minimum, natural - excess), height));
            return excess - (natural - child.DesiredSize.Width);
        }

        private static double ShrinkOrHide(UIElement child, double excess, double height, double minimum)
        {
            var natural = child.DesiredSize.Width;
            if (excess <= 0 || natural <= 0) return excess;

            var room = natural - excess;
            child.Measure(new Size(room < minimum ? 0 : Math.Max(0, room), height));
            return excess - (natural - child.DesiredSize.Width);
        }
    }
}
