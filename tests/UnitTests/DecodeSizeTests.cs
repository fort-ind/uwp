using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class DecodeSizeTests
    {
        [TestMethod]
        [DataRow(1000d, 1000d)]
        [DataRow(4000d, 2000d)]
        [DataRow(0d, 0d)]
        public void PicturesWithinTheBudgetAreNotLimited(double width, double height)
        {
            Assert.AreEqual(0, DecodeSize.WidthWithin(width, height, 8000000));
        }

        [TestMethod]
        [DataRow(4000d, 3000d)]
        [DataRow(3000d, 4000d)]
        [DataRow(12000d, 9000d)]
        [DataRow(800d, 40000d)]
        public void LargePicturesFitTheBudgetAndUseMostOfIt(double width, double height)
        {
            var limited = DecodeSize.WidthWithin(width, height, 8000000);
            var pixels = limited * (limited * height / width);

            Assert.IsTrue(limited > 0 && limited < width);
            Assert.IsTrue(pixels <= 8000000 && pixels > 7900000, pixels.ToString());
        }

        [TestMethod]
        [DataRow(640, 4032, 3024, 498)]
        [DataRow(640, 714, 1608, 187)]
        [DataRow(640, 691, 70, 498)]
        [DataRow(640, 534, 534, 422)]
        [DataRow(640, 173, 200, 173)]
        [DataRow(360, 4032, 3024, 360)]
        [DataRow(360, 714, 1608, 187)]
        public void ThumbnailsAreNeverDecodedLargerThanTheServerMakesThem(int wanted, int width, int height, int expected)
        {
            Assert.AreEqual(expected, DecodeSize.WidthFor(wanted, width, height, true));
        }

        [TestMethod]
        [DataRow(640, 4032, 3024, 640)]
        [DataRow(640, 300, 300, 300)]
        public void OriginalsAreNeverDecodedLargerThanTheyAre(int wanted, int width, int height, int expected)
        {
            Assert.AreEqual(expected, DecodeSize.WidthFor(wanted, width, height, false));
        }

        [TestMethod]
        [DataRow(640, true, 498)]
        [DataRow(360, true, 360)]
        [DataRow(640, false, 640)]
        public void PicturesOfUnknownSizeStillGetALimit(int wanted, bool isThumbnail, int expected)
        {
            Assert.AreEqual(expected, DecodeSize.WidthFor(wanted, null, null, isThumbnail));
            Assert.AreEqual(expected, DecodeSize.WidthFor(wanted, 0, 0, isThumbnail));
        }

        [TestMethod]
        [DataRow(276, 154, 4032, 3024, 276)]
        [DataRow(276, 154, 3024, 4032, 276)]
        [DataRow(276, 154, 3000, 1500, 308)]
        [DataRow(276, 154, 3000, 1000, 360)]
        [DataRow(276, 311, 3024, 4032, 276)]
        [DataRow(276, 311, 1000, 1000, 311)]
        [DataRow(276, 311, 4032, 3024, 360)]
        public void ATileAsksForWhatItCovers(double boxWidth, double boxHeight, int width, int height, double expected)
        {
            Assert.AreEqual(expected, DecodeSize.CoverWidth(boxWidth, boxHeight, width, height, 360), 0.01);
        }

        [TestMethod]
        public void ATileOfUnknownShapeAsksForTheMost()
        {
            Assert.AreEqual(360, DecodeSize.CoverWidth(276, 154, null, null, 360));
            Assert.AreEqual(360, DecodeSize.CoverWidth(276, 154, 0, 0, 360));
        }
    }
}
