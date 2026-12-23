using System;

namespace Fort.ind_UWP
{
    public static class DecodeSize
    {
        public static int WidthWithin(double width, double height, double maximumPixels)
        {
            if (width <= 0 || height <= 0 || maximumPixels <= 0) return 0;

            var pixels = width * height;
            if (pixels <= maximumPixels) return 0;

            return Math.Max(1, (int)Math.Floor(width * Math.Sqrt(maximumPixels / pixels)));
        }
    }
}
