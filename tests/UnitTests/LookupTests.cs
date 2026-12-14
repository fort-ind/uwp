using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class LookupTests
    {
        [TestMethod]
        public void LocalHandle()
        {
            var target = SocialLookupTarget.Parse("  @alice ");

            Assert.AreEqual(SocialLookupKind.Handle, target.Kind);
            Assert.AreEqual("alice", target.Username);
            Assert.IsNull(target.Host);
            Assert.IsFalse(target.IsRemote);
            Assert.AreEqual("https://social.fort1nd.com/@alice", target.FallbackUrl);
        }

        [TestMethod]
        public void RemoteHandle()
        {
            var target = SocialLookupTarget.Parse("@alice@example.org");

            Assert.AreEqual("example.org", target.Host);
            Assert.IsTrue(target.IsRemote);
            Assert.AreEqual("@alice@example.org", target.Display);
        }

        [TestMethod]
        public void TheInstancesOwnHostCountsAsLocal()
        {
            Assert.IsNull(SocialLookupTarget.Parse("@alice@SOCIAL.FORT1ND.COM").Host);
        }

        [TestMethod]
        public void InstanceNoteLink()
        {
            var target = SocialLookupTarget.Parse("https://social.fort1nd.com/notes/9abc/");

            Assert.AreEqual(SocialLookupKind.Note, target.Kind);
            Assert.AreEqual("9abc", target.NoteId);
            Assert.IsFalse(target.IsRemote);
        }

        [TestMethod]
        public void InstanceProfileLink()
        {
            var target = SocialLookupTarget.Parse("https://social.fort1nd.com/@bob@example.org");

            Assert.AreEqual(SocialLookupKind.Handle, target.Kind);
            Assert.AreEqual("bob", target.Username);
            Assert.AreEqual("example.org", target.Host);
            Assert.IsNotNull(target.Link);
        }

        [TestMethod]
        public void OtherWebLinksAreRemoteLinks()
        {
            var target = SocialLookupTarget.Parse("https://example.org/notes/1");

            Assert.AreEqual(SocialLookupKind.Link, target.Kind);
            Assert.IsTrue(target.IsRemote);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("   ")]
        [DataRow("alice")]
        [DataRow("@")]
        [DataRow("@alice@")]
        [DataRow("@alice@localhost")]
        [DataRow("@al ice")]
        [DataRow("ms-settings:privacy")]
        [DataRow("javascript:alert(1)")]
        [DataRow("http://")]
        public void NotSomethingToLookUp(string query)
        {
            Assert.IsNull(SocialLookupTarget.Parse(query));
        }

        [TestMethod]
        public void OverlongNamesAreRefused()
        {
            Assert.IsNull(SocialLookupTarget.Parse("@" + new string('a', 129)));
            Assert.IsNotNull(SocialLookupTarget.Parse("@" + new string('a', 128)));
        }
    }
}
