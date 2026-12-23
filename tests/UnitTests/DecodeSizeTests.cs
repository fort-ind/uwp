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
    }
}
