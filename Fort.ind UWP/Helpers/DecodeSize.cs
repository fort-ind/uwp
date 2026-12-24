using System;

namespace Fort.ind_UWP
{
    public static class DecodeSize
    {
        public const int ThumbnailMaximumWidth = 498;

        public const int ThumbnailMaximumHeight = 422;

        public static int WidthWithin(double width, double height, double maximumPixels)
        {
            if (width <= 0 || height <= 0 || maximumPixels <= 0) return 0;

            var pixels = width * height;
            if (pixels <= maximumPixels) return 0;

            return Math.Max(1, (int)Math.Floor(width * Math.Sqrt(maximumPixels / pixels)));
        }

        public static double CoverWidth(double boxWidth, double boxHeight, int? width, int? height, double maximumWidth)
        {
            if (!width.HasValue || !height.HasValue || width.Value <= 0 || height.Value <= 0) return maximumWidth;

            return Math.Min(maximumWidth, Math.Max(boxWidth, boxHeight * width.Value / height.Value));
        }

        public static int WidthFor(int wantedPixels, int? width, int? height, bool isThumbnail)
        {
            var known = width.HasValue && height.HasValue && width.Value > 0 && height.Value > 0;
            var natural = known ? (double)width.Value : double.PositiveInfinity;

            if (isThumbnail)
            {
                natural = known
                          ? width.Value * Math.Min(1, Math.Min((double)ThumbnailMaximumWidth / width.Value, (double)ThumbnailMaximumHeight / height.Value))
                          : ThumbnailMaximumWidth;
            }

            return Math.Max(1, (int)Math.Round(Math.Min(wantedPixels, natural)));
        }
    }
}
