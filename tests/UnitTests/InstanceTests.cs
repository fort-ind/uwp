using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class InstanceTests
    {
        private static SocialInstance Parse(string json)
        {
            return SocialInstance.FromJson(JsonText.ParseObject(json));
        }

        [TestMethod]
        public void SvgFaviconIsSvg()
        {
            var instance = Parse("{\"name\":\"boopkey!\",\"faviconUrl\":\"https://synth.download/assets/synth.download/boopkey/boopkey.svg\",\"iconUrl\":\"https://synth.download/assets/synth.download/boopkey/boopkey.svg\"}");

            Assert.IsTrue(instance.ImageIsSvg);
        }

        [TestMethod]
        public void SvgIsReadFromThePathNotTheQuery()
        {
            Assert.IsTrue(Parse("{\"faviconUrl\":\"https://example.org/Favicon.SVG?v=3\"}").ImageIsSvg);
            Assert.IsFalse(Parse("{\"faviconUrl\":\"https://example.org/favicon.png?format=.svg\"}").ImageIsSvg);
        }

        [TestMethod]
        public void BitmapFaviconIsNotSvg()
        {
            Assert.IsFalse(Parse("{\"faviconUrl\":\"https://example.org/favicon.ico\"}").ImageIsSvg);
        }

        [TestMethod]
        public void HttpFaviconFallsBackToTheHttpsIcon()
        {
            var instance = Parse("{\"faviconUrl\":\"http://example.org/favicon.png\",\"iconUrl\":\"https://example.org/icon.svg\"}");

            Assert.AreEqual("https://example.org/icon.svg", instance.ImageUri.AbsoluteUri);
            Assert.IsTrue(instance.ImageIsSvg);
        }

        [TestMethod]
        public void NoUsableImageIsNotSvg()
        {
            var instance = Parse("{\"name\":\"Example\",\"faviconUrl\":\"http://example.org/favicon.svg\"}");

            Assert.IsNull(instance.ImageUri);
            Assert.IsFalse(instance.ImageIsSvg);
        }
    }
}
