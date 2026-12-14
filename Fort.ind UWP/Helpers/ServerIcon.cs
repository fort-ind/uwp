using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Fort.ind_UWP
{
    internal static class ServerIcon
    {
        public static void Show(Image target, SocialInstance instance, int size)
        {
            if (target == null) return;

            var uri = instance == null ? null : instance.ImageUri;
            if (uri == null)
            {
                target.Source = null;
                target.Visibility = Visibility.Collapsed;
                return;
            }

            target.Source = instance.ImageIsSvg ? Svg(target, uri) : Bitmap(target, uri, size);
            target.Visibility = Visibility.Visible;
        }

        private static ImageSource Svg(Image target, Uri uri)
        {
            var source = new SvgImageSource();
            TypedEventHandler<SvgImageSource, SvgImageSourceFailedEventArgs> failed = null;
            failed = (sender, e) =>
            {
                sender.OpenFailed -= failed;
                Hide(target, sender);
            };
            source.OpenFailed += failed;
            source.UriSource = uri;
            return source;
        }

        private static ImageSource Bitmap(Image target, Uri uri, int size)
        {
            var bitmap = RemoteImage.Load(uri, size, size);
            ExceptionRoutedEventHandler failed = null;
            failed = (sender, e) =>
            {
                bitmap.ImageFailed -= failed;
                Hide(target, bitmap);
            };
            bitmap.ImageFailed += failed;
            return bitmap;
        }

        private static void Hide(Image target, ImageSource source)
        {
            if (ReferenceEquals(target.Source, source)) target.Visibility = Visibility.Collapsed;
        }
    }
}
