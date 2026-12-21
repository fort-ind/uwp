using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class UnreadTextTests
    {
        [TestMethod]
        [DataRow(1, "1")]
        [DataRow(99, "99")]
        [DataRow(100, "99+")]
        [DataRow(4000, "99+")]
        public void CountsStopAtNinetyNine(int count, string expected)
        {
            Assert.AreEqual(expected, UnreadText.Short(count));
        }
    }
}
