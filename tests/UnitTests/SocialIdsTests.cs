using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class SocialIdsTests
    {
        [TestMethod]
        public void LaterIdsAreNewer()
        {
            Assert.IsTrue(SocialIds.IsNewer("a5k2z00000000001", "a5k2y00000000009"));
            Assert.IsFalse(SocialIds.IsNewer("a5k2y00000000009", "a5k2z00000000001"));
            Assert.IsFalse(SocialIds.IsNewer("a5k2z00000000001", "a5k2z00000000001"));
        }

        [TestMethod]
        public void AnyIdIsNewerThanNoneAndNoneIsNeverNewer()
        {
            Assert.IsTrue(SocialIds.IsNewer("a", null));
            Assert.IsFalse(SocialIds.IsNewer(null, "a"));
            Assert.IsFalse(SocialIds.IsNewer("", null));
        }

        [TestMethod]
        public void NewestIgnoresOrderAndMissingIds()
        {
            Assert.AreEqual("c", SocialIds.Newest("b", new[] { "a", null, "c", "b" }));
            Assert.AreEqual("d", SocialIds.Newest("d", new[] { "a", "c" }));
            Assert.AreEqual("d", SocialIds.Newest("d", null));
            Assert.IsNull(SocialIds.Newest(null, new string[] { null, "" }));
        }
    }
}
