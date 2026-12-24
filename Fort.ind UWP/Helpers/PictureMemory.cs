using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Fort.ind_UWP
{
    internal static class PictureMemory
    {
        private const int FrameCount = 5;

        public const int CollectionsAfterScroll = 1;

        public const int CollectionsAfterUnload = 2;

        private const double FaintOpacity = 0.01;

        private static readonly TimeSpan Delay = TimeSpan.FromSeconds(1.5);

        [ThreadStatic]
        private static Pulse t_pulse;

        public static void ReleaseSoon(int collections = 0)
        {
            try
            {
                (t_pulse ?? (t_pulse = new Pulse())).Restart(collections);
            }
            catch (Exception ex)
            {
                AppLog.Error("PictureMemory: could not schedule a release", ex);
            }
        }

        public static void ForgetCurrentView()
        {
            var pulse = t_pulse;
            t_pulse = null;
            if (pulse != null) pulse.Stop();
        }

        private static Panel RootPanel()
        {
            var frame = Window.Current.Content as Frame;
            var page = frame == null ? null : frame.Content as Page;
            return page == null ? null : page.Content as Panel;
        }

        private sealed class Pulse
        {
            private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = Delay };

            private Panel _root;

            private Border _dot;

            private int _framesLeft;

            private int _collectionsLeft;

            public Pulse()
            {
                _timer.Tick += Timer_Tick;
            }

            public void Restart(int collections)
            {
                Stop();
                _collectionsLeft = Math.Max(_collectionsLeft, collections);
                _timer.Start();
            }

            public void Stop()
            {
                _timer.Stop();
                if (_dot == null) return;

                CompositionTarget.Rendering -= OnRendering;
                _root.Children.Remove(_dot);
                _root = null;
                _dot = null;
            }

            private void Timer_Tick(object sender, object e)
            {
                try
                {
                    if (_collectionsLeft > 0)
                    {
                        _collectionsLeft--;
                        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, _collectionsLeft == 0);
                        return;
                    }

                    _timer.Stop();
                    _root = RootPanel();
                    if (_root == null) return;

                    _dot = new Border
                    {
                        Width = 1,
                        Height = 1,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Top,
                        Background = new SolidColorBrush(Colors.Gray),
                        Opacity = FaintOpacity,
                        IsHitTestVisible = false
                    };
                    AutomationProperties.SetAccessibilityView(_dot, AccessibilityView.Raw);
                    _root.Children.Add(_dot);
                    _framesLeft = FrameCount;
                    CompositionTarget.Rendering += OnRendering;
                }
                catch (Exception ex)
                {
                    AppLog.Error("PictureMemory: could not start drawing", ex);
                }
            }

            private void OnRendering(object sender, object e)
            {
                try
                {
                    if (--_framesLeft <= 0)
                    {
                        Stop();
                        return;
                    }

                    _dot.Opacity = _framesLeft % 2 == 0 ? FaintOpacity : FaintOpacity * 2;
                }
                catch (Exception ex)
                {
                    AppLog.Error("PictureMemory: could not draw a frame", ex);
                    Stop();
                }
            }
        }
    }
}
