using System.Runtime.CompilerServices;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Fort.ind_UWP
{
    public static class PanelGap
    {
        public static readonly DependencyProperty ItemsProperty =
            DependencyProperty.RegisterAttached("Items", typeof(double), typeof(PanelGap), new PropertyMetadata(0d, OnItemsChanged));

        public static readonly DependencyProperty ColumnsProperty =
            DependencyProperty.RegisterAttached("Columns", typeof(double), typeof(PanelGap), new PropertyMetadata(0d, OnColumnsChanged));

        public static readonly DependencyProperty RowsProperty =
            DependencyProperty.RegisterAttached("Rows", typeof(double), typeof(PanelGap), new PropertyMetadata(0d, OnRowsChanged));

        private static readonly DependencyProperty IsWatchedProperty =
            DependencyProperty.RegisterAttached("IsWatched", typeof(bool), typeof(PanelGap), new PropertyMetadata(false));

        private static readonly DependencyProperty AddedProperty =
            DependencyProperty.RegisterAttached("Added", typeof(Thickness), typeof(PanelGap), new PropertyMetadata(default(Thickness)));

        public static double GetItems(StackPanel panel)
        {
            return (double)panel.GetValue(ItemsProperty);
        }

        public static void SetItems(StackPanel panel, double value)
        {
            panel.SetValue(ItemsProperty, value);
        }

        public static double GetColumns(Grid grid)
        {
            return (double)grid.GetValue(ColumnsProperty);
        }

        public static void SetColumns(Grid grid, double value)
        {
            grid.SetValue(ColumnsProperty, value);
        }

        public static double GetRows(Grid grid)
        {
            return (double)grid.GetValue(RowsProperty);
        }

        public static void SetRows(Grid grid, double value)
        {
            grid.SetValue(RowsProperty, value);
        }

        public static void Refresh(Panel panel)
        {
            if ((bool)panel.GetValue(IsWatchedProperty)) Spread(panel);
        }

        private static void OnItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var panel = d as StackPanel;
            if (panel == null) return;

            if (ApiContracts.Has1709) ApplySpacing(panel, (double)e.NewValue);
            else Watch(panel);
        }

        private static void OnColumnsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var grid = d as Grid;
            if (grid == null) return;

            if (ApiContracts.Has1709) ApplyColumnSpacing(grid, (double)e.NewValue);
            else Watch(grid);
        }

        private static void OnRowsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var grid = d as Grid;
            if (grid == null) return;

            if (ApiContracts.Has1709) ApplyRowSpacing(grid, (double)e.NewValue);
            else Watch(grid);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplySpacing(StackPanel panel, double value)
        {
            panel.Spacing = value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyColumnSpacing(Grid grid, double value)
        {
            grid.ColumnSpacing = value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyRowSpacing(Grid grid, double value)
        {
            grid.RowSpacing = value;
        }

        private static void Watch(Panel panel)
        {
            if (!(bool)panel.GetValue(IsWatchedProperty))
            {
                panel.SetValue(IsWatchedProperty, true);
                panel.Loaded += Panel_Loaded;
                panel.SizeChanged += Panel_SizeChanged;
            }

            Spread(panel);
        }

        private static void Panel_Loaded(object sender, RoutedEventArgs e)
        {
            Spread((Panel)sender);
        }

        private static void Panel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Spread((Panel)sender);
        }

        private static void Spread(Panel panel)
        {
            var stack = panel as StackPanel;
            if (stack != null)
            {
                SpreadStack(stack, GetItems(stack));
                return;
            }

            var grid = panel as Grid;
            if (grid != null) SpreadGrid(grid, GetColumns(grid), GetRows(grid));
        }

        private static void SpreadStack(StackPanel stack, double gap)
        {
            var horizontal = stack.Orientation == Orientation.Horizontal;
            var first = true;
            foreach (var child in stack.Children)
            {
                var element = child as FrameworkElement;
                if (element == null) continue;

                var leading = first ? 0 : gap;
                SetAdded(element, horizontal ? new Thickness(leading, 0, 0, 0) : new Thickness(0, leading, 0, 0));
                if (element.IsShown()) first = false;
            }
        }

        private static void SpreadGrid(Grid grid, double columnGap, double rowGap)
        {
            foreach (var child in grid.Children)
            {
                var element = child as FrameworkElement;
                if (element == null) continue;

                SetAdded(element, new Thickness(Grid.GetColumn(element) > 0 ? columnGap : 0,
                                                Grid.GetRow(element) > 0 ? rowGap : 0,
                                                0,
                                                0));
            }
        }

        private static void SetAdded(FrameworkElement element, Thickness wanted)
        {
            var added = (Thickness)element.GetValue(AddedProperty);
            if (added.Equals(wanted)) return;

            var margin = element.Margin;
            element.Margin = new Thickness(margin.Left - added.Left + wanted.Left,
                                           margin.Top - added.Top + wanted.Top,
                                           margin.Right,
                                           margin.Bottom);
            element.SetValue(AddedProperty, wanted);
        }
    }
}
