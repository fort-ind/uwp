using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.UI;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Fort.ind_UWP
{
    public static class BlurhashImage
    {
        [ThreadStatic]
        private static PlaceholderCache t_placeholders;

        public static WriteableBitmap CachedBitmap(string blurhash, int width, int height)
        {
            if (string.IsNullOrEmpty(blurhash)) return null;

            var cache = t_placeholders ?? (t_placeholders = new PlaceholderCache());
            return cache.Get(new PlaceholderKey(blurhash, width, height));
        }

        public static void ForgetCurrentView()
        {
            t_placeholders = null;
        }

        public static byte[] Decode(string blurhash, int width, int height)
        {
            if (string.IsNullOrEmpty(blurhash)) return null;

            try
            {
                return Blurhash.DecodeToBgra(blurhash, width, height);
            }
            catch (Exception ex)
            {
                AppLog.Error("BlurhashImage: decode failed", ex);
                return null;
            }
        }

        public static WriteableBitmap CreateBitmap(string blurhash, int width, int height)
        {
            return CreateBitmap(Decode(blurhash, width, height), width, height);
        }

        public static WriteableBitmap CreateBitmap(byte[] pixels, int width, int height)
        {
            if (pixels == null || pixels.Length != width * height * 4) return null;

            try
            {
                WriteableBitmap bitmap = new WriteableBitmap(width, height);
                using (var stream = bitmap.PixelBuffer.AsStream())
                {
                    stream.Write(pixels, 0, pixels.Length);
                }
                bitmap.Invalidate();
                return bitmap;
            }
            catch (Exception ex)
            {
                AppLog.Error("BlurhashImage: placeholder failed", ex);
                return null;
            }
        }

        public static Brush CreateBrush(string blurhash, int width, int height, Stretch stretch)
        {
            return CreateBrush(Decode(blurhash, width, height), width, height, stretch);
        }

        public static Brush CreateBrush(byte[] pixels, int width, int height, Stretch stretch)
        {
            var bitmap = CreateBitmap(pixels, width, height);
            return bitmap == null ? null : new ImageBrush { ImageSource = bitmap, Stretch = stretch };
        }

        public static Color? AverageColor(byte[] pixels, int width, int height, double fromRow, double toRow)
        {
            if (pixels == null || width <= 0 || height <= 0 || pixels.Length != width * height * 4) return null;

            var first = Math.Max(0, Math.Min(height - 1, (int)Math.Floor(fromRow * height)));
            var last = Math.Max(first + 1, Math.Min(height, (int)Math.Ceiling(toRow * height)));

            long b = 0, g = 0, r = 0;
            var count = 0;
            for (var y = first; y < last; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var offset = (y * width + x) * 4;
                    b += pixels[offset];
                    g += pixels[offset + 1];
                    r += pixels[offset + 2];
                    count++;
                }
            }

            if (count == 0) return null;

            return Color.FromArgb(255, (byte)(r / count), (byte)(g / count), (byte)(b / count));
        }

        private struct PlaceholderKey : IEquatable<PlaceholderKey>
        {
            public PlaceholderKey(string blurhash, int width, int height)
            {
                Blurhash = blurhash;
                Width = width;
                Height = height;
            }

            public string Blurhash { get; }

            public int Width { get; }

            public int Height { get; }

            public bool Equals(PlaceholderKey other)
            {
                return Width == other.Width
                       && Height == other.Height
                       && string.Equals(Blurhash, other.Blurhash, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is PlaceholderKey && Equals((PlaceholderKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (StringComparer.Ordinal.GetHashCode(Blurhash) * 31 + Width) * 31 + Height;
                }
            }
        }

        private sealed class PlaceholderEntry
        {
            public PlaceholderEntry(PlaceholderKey key, WriteableBitmap bitmap)
            {
                Key = key;
                Bitmap = bitmap;
            }

            public PlaceholderKey Key { get; }

            public WriteableBitmap Bitmap { get; }
        }

        private sealed class PlaceholderCache
        {
            private readonly Dictionary<PlaceholderKey, LinkedListNode<PlaceholderEntry>> _entries =
                new Dictionary<PlaceholderKey, LinkedListNode<PlaceholderEntry>>();

            private readonly LinkedList<PlaceholderEntry> _recent = new LinkedList<PlaceholderEntry>();

            public WriteableBitmap Get(PlaceholderKey key)
            {
                LinkedListNode<PlaceholderEntry> node;
                if (_entries.TryGetValue(key, out node))
                {
                    _recent.Remove(node);
                    _recent.AddFirst(node);
                    return node.Value.Bitmap;
                }

                var bitmap = CreateBitmap(key.Blurhash, key.Width, key.Height);
                if (bitmap == null) return null;

                _entries[key] = _recent.AddFirst(new PlaceholderEntry(key, bitmap));

                var capacity = MemoryService.PlaceholderCacheSize;
                while (_recent.Count > capacity)
                {
                    var oldest = _recent.Last;
                    _recent.RemoveLast();
                    _entries.Remove(oldest.Value.Key);
                }

                return bitmap;
            }
        }
    }
}
