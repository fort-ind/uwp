using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Fort.ind_UWP
{
    public sealed class SocialPresenceDot : UserControl
    {
        private static readonly Color OnlineColor = Color.FromArgb(0xFF, 0x58, 0xD4, 0xC9);

        private static readonly Color ActiveColor = Color.FromArgb(0xFF, 0xE4, 0xBC, 0x48);

        private static readonly Color OfflineColor = Color.FromArgb(0xFF, 0xEA, 0x53, 0x53);

        public static readonly DependencyProperty StatusProperty =
            DependencyProperty.Register("Status", typeof(SocialOnlineStatus), typeof(SocialPresenceDot),
                                        new PropertyMetadata(SocialOnlineStatus.Unknown, OnStatusChanged));

        [ThreadStatic]
        private static SolidColorBrush t_online;

        [ThreadStatic]
        private static SolidColorBrush t_active;

        [ThreadStatic]
        private static SolidColorBrush t_offline;

        private readonly Ellipse _dot = new Ellipse { StrokeThickness = 2 };

        public SocialPresenceDot()
        {
            Width = 12;
            Height = 12;
            IsTabStop = false;
            IsHitTestVisible = false;
            Visibility = Visibility.Collapsed;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
            _dot.SetBinding(Shape.StrokeProperty, new Binding { Source = this, Path = new PropertyPath("BorderBrush") });
            Content = _dot;
        }

        public SocialOnlineStatus Status
        {
            get { return (SocialOnlineStatus)GetValue(StatusProperty); }
            set { SetValue(StatusProperty, value); }
        }

        public static string NameOf(SocialOnlineStatus status)
        {
            switch (status)
            {
                case SocialOnlineStatus.Online: return LocalizedStrings.Get("SocialPresenceOnline");
                case SocialOnlineStatus.Active: return LocalizedStrings.Get("SocialPresenceActive");
                case SocialOnlineStatus.Offline: return LocalizedStrings.Get("SocialPresenceOffline");
                default: return null;
            }
        }

        private static void OnStatusChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var dot = sender as SocialPresenceDot;
            if (dot == null) return;

            try
            {
                dot.Apply((SocialOnlineStatus)e.NewValue);
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialPresenceDot: could not show the status", ex);
            }
        }

        private void Apply(SocialOnlineStatus status)
        {
            var fill = BrushFor(status);
            _dot.Fill = fill;
            Visibility = fill == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private static Brush BrushFor(SocialOnlineStatus status)
        {
            switch (status)
            {
                case SocialOnlineStatus.Online: return t_online ?? (t_online = new SolidColorBrush(OnlineColor));
                case SocialOnlineStatus.Active: return t_active ?? (t_active = new SolidColorBrush(ActiveColor));
                case SocialOnlineStatus.Offline: return t_offline ?? (t_offline = new SolidColorBrush(OfflineColor));
                default: return null;
            }
        }
    }
}
