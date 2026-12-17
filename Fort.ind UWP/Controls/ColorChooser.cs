using System;
using System.Runtime.CompilerServices;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using MuxcColorPicker = Microsoft.UI.Xaml.Controls.ColorPicker;

namespace Fort.ind_UWP
{
    public sealed class ColorChooser : Grid
    {
        private readonly Picker _picker;

        public ColorChooser()
        {
            _picker = ApiContracts.Has1709 ? CreatePlatformPicker() : new WinUIPicker();
            _picker.Changed += color => ColorChanged?.Invoke(color);
            Children.Add(_picker.Element);
        }

        internal event Action<Color> ColorChanged;

        internal Color Color
        {
            get { return _picker.Color; }
            set { _picker.Color = value; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Picker CreatePlatformPicker()
        {
            return new PlatformPicker();
        }

        private abstract class Picker
        {
            public event Action<Color> Changed;

            public FrameworkElement Element { get; protected set; }

            public abstract Color Color { get; set; }

            protected void Raise(Color color)
            {
                Changed?.Invoke(color);
            }
        }

        private sealed class PlatformPicker : Picker
        {
            private readonly ColorPicker _control = new ColorPicker
            {
                IsAlphaEnabled = false,
                IsHexInputVisible = true,
                IsColorChannelTextInputVisible = true
            };

            public PlatformPicker()
            {
                Element = _control;
                _control.ColorChanged += (sender, args) => Raise(args.NewColor);
            }

            public override Color Color
            {
                get { return _control.Color; }
                set { _control.Color = value; }
            }
        }

        private sealed class WinUIPicker : Picker
        {
            private readonly MuxcColorPicker _control = new MuxcColorPicker
            {
                IsAlphaEnabled = false,
                IsHexInputVisible = true,
                IsColorChannelTextInputVisible = true
            };

            public WinUIPicker()
            {
                Element = _control;
                _control.ColorChanged += (sender, args) => Raise(args.NewColor);
            }

            public override Color Color
            {
                get { return _control.Color; }
                set { _control.Color = value; }
            }
        }
    }
}
