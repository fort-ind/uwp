using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class LinkTests
    {
        private const string Instance = "https://social.fort1nd.com";

        [TestMethod]
        [DataRow("https://example.com/x")]
        [DataRow("http://example.com")]
        [DataRow("HTTPS://EXAMPLE.COM/")]
        public void WebUrisAreAccepted(string value)
        {
            Assert.IsNotNull(WebLauncher.TryCreateWebUri(value));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("example.com")]
        [DataRow("ms-settings:privacy")]
        [DataRow("file:///C:/Windows/win.ini")]
        [DataRow("javascript:alert(1)")]
        [DataRow("shell:startup")]
        [DataRow("fortind:callback?session=x")]
        public void NonWebUrisAreRefused(string value)
        {
            Assert.IsNull(WebLauncher.TryCreateWebUri(value));
        }

        [TestMethod]
        public void FetchUrisMustBeHttps()
        {
            Assert.IsNull(WebLauncher.TryCreateFetchUri("http://example.com/a.png"));
            Assert.IsNotNull(WebLauncher.TryCreateFetchUri("https://example.com/a.png"));
        }

        [TestMethod]
        public async Task LaunchRefusesNonWebUris()
        {
            Assert.IsFalse(await WebLauncher.LaunchAsync("ms-settings:privacy"));
            lock (Windows.System.Launcher.Launched)
            {
                Assert.IsFalse(Windows.System.Launcher.Launched.Exists(uri => uri.Scheme == "ms-settings"));
            }

            Assert.IsTrue(await WebLauncher.LaunchAsync("https://example.com/"));
        }

        [TestMethod]
        public void UserUrls()
        {
            Assert.AreEqual(Instance + "/@alice", SocialLinks.UserUrl("alice", null));
            Assert.AreEqual(Instance + "/@alice@example.org", SocialLinks.UserUrl("alice", "example.org"));
            Assert.IsNull(SocialLinks.UserUrl(" ", "example.org"));
        }

        [TestMethod]
        public void UserUrlDropsAHostThatIsNotAHost()
        {
            Assert.AreEqual(Instance + "/@alice", SocialLinks.UserUrl("alice", "evil.com/x"));
        }

        [TestMethod]
        public void UserUrlEscapesTheUsername()
        {
            var url = SocialLinks.UserUrl("a/../..", null);

            Assert.AreEqual(Instance + "/@a%2F..%2F..", url);
            Assert.AreEqual("social.fort1nd.com", new Uri(url).Host);
        }

        [TestMethod]
        public void NoteTagAndSearchUrls()
        {
            Assert.AreEqual(Instance + "/notes/abc123", SocialLinks.NoteUrl("abc123"));
            Assert.IsNull(SocialLinks.NoteUrl(""));
            Assert.AreEqual(Instance + "/tags/c%23", SocialLinks.TagUrl("c#"));
            Assert.AreEqual(Instance + "/search?q=hi%20there", SocialLinks.SearchUrl("  hi there "));
        }

        [TestMethod]
        public void StaticEmojiUriGoesThroughTheInstanceProxy()
        {
            var uri = SocialLinks.StaticEmojiUri("http://cdn.example/e.png");

            Assert.IsNotNull(uri);
            Assert.AreEqual("https", uri.Scheme);
            Assert.AreEqual("social.fort1nd.com", uri.Host);
            StringAssert.Contains(uri.Query, "url=http%3A%2F%2Fcdn.example%2Fe.png");
            Assert.IsNull(SocialLinks.StaticEmojiUri("javascript:alert(1)"));
        }

        [TestMethod]
        public void FormatHandle()
        {
            Assert.AreEqual("@a", SocialLinks.FormatHandle("a", null));
            Assert.AreEqual("@a@h.example", SocialLinks.FormatHandle("a", "h.example"));
            Assert.AreEqual("", SocialLinks.FormatHandle(null, "h.example"));
        }

        [TestMethod]
        public void SmallPicturesGoThroughTheInstanceProxy()
        {
            Assert.AreEqual(Instance + "/proxy/static.webp?url=https%3A%2F%2Fexample.com%2Fa%20b.png%3Fx%3D1&static=1".Replace("%20", "%2520"),
                            SocialLinks.SmallPictureUrl("https://example.com/a%20b.png?x=1"));
        }

        [TestMethod]
        public void SmallPicturesOfTheInstanceItselfAreProxiedToo()
        {
            Assert.AreEqual(Instance + "/proxy/static.webp?url=https%3A%2F%2Fsocial.fort1nd.com%2Ffiles%2Fwebpublic-1&static=1",
                            SocialLinks.SmallPictureUrl(Instance + "/files/webpublic-1"));
        }

        [TestMethod]
        public void AProxiedPictureIsNotProxiedTwice()
        {
            Assert.AreEqual(SocialLinks.SmallPictureUrl("https://example.com/a.png?x=1&y=2"),
                            SocialLinks.SmallPictureUrl(Instance + "/proxy/image.webp?url=https%3A%2F%2Fexample.com%2Fa.png%3Fx%3D1%26y%3D2"));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("file:///C:/a.png")]
        [DataRow("https://social.fort1nd.com/proxy/image.webp")]
        [DataRow("https://social.fort1nd.com/proxy/image.webp?url=file%3A%2F%2F%2FC%3A%2Fa.png")]
        public void PicturesWithoutAWebAddressHaveNoSmallCopy(string value)
        {
            Assert.IsNull(SocialLinks.SmallPictureUrl(value));
        }
    }
}
