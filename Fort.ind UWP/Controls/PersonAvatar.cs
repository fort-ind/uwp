using System.Runtime.CompilerServices;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using MuxcPersonPicture = Microsoft.UI.Xaml.Controls.PersonPicture;

namespace Fort.ind_UWP
{
    public sealed class PersonAvatar : Grid
    {
        public static readonly DependencyProperty DisplayNameProperty =
            DependencyProperty.Register(nameof(DisplayName), typeof(string), typeof(PersonAvatar),
                                        new PropertyMetadata("", (d, e) => ((PersonAvatar)d)._picture.SetDisplayName((string)e.NewValue)));

        public static readonly DependencyProperty ProfilePictureProperty =
            DependencyProperty.Register(nameof(ProfilePicture), typeof(ImageSource), typeof(PersonAvatar),
                                        new PropertyMetadata(null, (d, e) => ((PersonAvatar)d)._picture.SetProfilePicture((ImageSource)e.NewValue)));

        public static readonly DependencyProperty BadgeGlyphProperty =
            DependencyProperty.Register(nameof(BadgeGlyph), typeof(string), typeof(PersonAvatar),
                                        new PropertyMetadata("", (d, e) => ((PersonAvatar)d)._picture.SetBadgeGlyph((string)e.NewValue)));

        private readonly Picture _picture;

        public PersonAvatar()
        {
            _picture = ApiContracts.Has1709 ? CreatePlatformPicture() : new WinUIPicture();
            Children.Add(_picture.Element);

            RegisterPropertyChangedCallback(WidthProperty, (d, p) => _picture.Element.Width = Width);
            RegisterPropertyChangedCallback(HeightProperty, (d, p) => _picture.Element.Height = Height);
        }

        public string DisplayName
        {
            get { return (string)GetValue(DisplayNameProperty); }
            set { SetValue(DisplayNameProperty, value); }
        }

        public ImageSource ProfilePicture
        {
            get { return (ImageSource)GetValue(ProfilePictureProperty); }
            set { SetValue(ProfilePictureProperty, value); }
        }

        public string BadgeGlyph
        {
            get { return (string)GetValue(BadgeGlyphProperty); }
            set { SetValue(BadgeGlyphProperty, value); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Picture CreatePlatformPicture()
        {
            return new PlatformPicture();
        }

        private abstract class Picture
        {
            public FrameworkElement Element { get; protected set; }

            public abstract void SetDisplayName(string value);

            public abstract void SetProfilePicture(ImageSource value);

            public abstract void SetBadgeGlyph(string value);
        }

        private sealed class PlatformPicture : Picture
        {
            private readonly PersonPicture _control = new PersonPicture { IsTabStop = false };

            public PlatformPicture()
            {
                Element = _control;
            }

            public override void SetDisplayName(string value)
            {
                _control.DisplayName = value ?? "";
            }

            public override void SetProfilePicture(ImageSource value)
            {
                _control.ProfilePicture = value;
            }

            public override void SetBadgeGlyph(string value)
            {
                _control.BadgeGlyph = value ?? "";
            }
        }

        private sealed class WinUIPicture : Picture
        {
            private readonly MuxcPersonPicture _control = new MuxcPersonPicture { IsTabStop = false };

            public WinUIPicture()
            {
                Element = _control;
            }

            public override void SetDisplayName(string value)
            {
                _control.DisplayName = value ?? "";
            }

            public override void SetProfilePicture(ImageSource value)
            {
                _control.ProfilePicture = value;
            }

            public override void SetBadgeGlyph(string value)
            {
                _control.BadgeGlyph = value ?? "";
            }
        }
    }
}
