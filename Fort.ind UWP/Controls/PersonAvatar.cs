using System.Runtime.CompilerServices;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;
using MuxcPersonPicture = Microsoft.UI.Xaml.Controls.PersonPicture;

namespace Fort.ind_UWP
{
    public sealed class PersonAvatar : Grid
    {
        public static readonly DependencyProperty DisplayNameProperty =
            DependencyProperty.Register(nameof(DisplayName), typeof(string), typeof(PersonAvatar),
                                        new PropertyMetadata("", (d, e) => ((PersonAvatar)d).InvalidateMeasure()));

        public static readonly DependencyProperty ProfilePictureProperty =
            DependencyProperty.Register(nameof(ProfilePicture), typeof(ImageSource), typeof(PersonAvatar),
                                        new PropertyMetadata(null, (d, e) => ((PersonAvatar)d).InvalidateMeasure()));

        public static readonly DependencyProperty BadgeGlyphProperty =
            DependencyProperty.Register(nameof(BadgeGlyph), typeof(string), typeof(PersonAvatar),
                                        new PropertyMetadata("", (d, e) => ((PersonAvatar)d).InvalidateMeasure()));

        private const string PlateStyleKey = "PersonAvatarPlateStyle";

        private Picture _initials;

        private Ellipse _plate;

        private Ellipse _photo;

        private ImageBrush _photoBrush;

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

        protected override Size MeasureOverride(Size availableSize)
        {
            if (ProfilePicture != null && string.IsNullOrEmpty(BadgeGlyph)) ShowPhoto();
            else ShowInitials();

            return base.MeasureOverride(availableSize);
        }

        private void ShowPhoto()
        {
            if (_photo == null)
            {
                _photoBrush = new ImageBrush { Stretch = Stretch.UniformToFill };
                _plate = new Ellipse { Style = (Style)Application.Current.Resources[PlateStyleKey] };
                _photo = new Ellipse { Fill = _photoBrush, FlowDirection = FlowDirection.LeftToRight };
                Children.Add(_plate);
                Children.Add(_photo);
            }

            _photoBrush.ImageSource = ProfilePicture;
            if (_initials != null) _initials.SetProfilePicture(null);
            ShowParts(true);
        }

        private void ShowInitials()
        {
            if (_initials == null)
            {
                _initials = ApiContracts.Has1709 ? CreatePlatformPicture() : new WinUIPicture();
                Children.Add(_initials.Element);
            }

            _initials.Element.Width = Width;
            _initials.Element.Height = Height;
            _initials.SetDisplayName(DisplayName);
            _initials.SetProfilePicture(ProfilePicture);
            _initials.SetBadgeGlyph(BadgeGlyph);
            if (_photo != null) _photoBrush.ImageSource = null;
            ShowParts(false);
        }

        private void ShowParts(bool photo)
        {
            if (_photo != null)
            {
                _plate.Visibility = photo ? Visibility.Visible : Visibility.Collapsed;
                _photo.Visibility = _plate.Visibility;
            }

            if (_initials != null) _initials.Element.Visibility = photo ? Visibility.Collapsed : Visibility.Visible;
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
