using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class TimeTextTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

        [TestMethod]
        [DataRow("0", 0L)]
        [DataRow("  +5", 5L)]
        [DataRow("-1", -1L)]
        [DataRow("1700000000abc", 1700000000L)]
        [DataRow("253402300799", 253402300799L)]
        public void UnixTimeParses(string content, long seconds)
        {
            DateTimeOffset time;
            Assert.IsTrue(UnixTimeText.TryParse(content, out time));
            Assert.AreEqual(DateTimeOffset.FromUnixTimeSeconds(seconds), time);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("abc")]
        [DataRow("-")]
        [DataRow("1234567890123")]
        [DataRow("253402300800")]
        [DataRow("**1**")]
        public void UnixTimeRefuses(string content)
        {
            DateTimeOffset time;
            Assert.IsFalse(UnixTimeText.TryParse(content, out time));
        }

        [TestMethod]
        [DataRow(-30d, "30s ago")]
        [DataRow(-5d, "Just now")]
        [DataRow(2d, "Just now")]
        [DataRow(-90d, "1m ago")]
        [DataRow(-7200d, "2h ago")]
        [DataRow(-86400d * 3, "3d ago")]
        [DataRow(-86400d * 14, "2w ago")]
        [DataRow(-86400d * 400, "1y ago")]
        [DataRow(30d, "In 30s")]
        [DataRow(86400d * 3 + 60, "In 3d")]
        public void Ago(double offsetSeconds, string expected)
        {
            Assert.AreEqual(expected, UnixTimeText.Ago(Now.AddSeconds(offsetSeconds), Now));
        }

        [TestMethod]
        public void LabelIsAbsoluteThenRelative()
        {
            StringAssert.EndsWith(UnixTimeText.Label(Now, Now), " (Just now)");
        }

        [TestMethod]
        [DataRow(-30d, "now")]
        [DataRow(-300d, "5m")]
        [DataRow(-3 * 3600d, "3h")]
        [DataRow(-2 * 86400d, "2d")]
        public void RelativeShort(double offsetSeconds, string expected)
        {
            Assert.AreEqual(expected, RelativeTime.Short(Now.AddSeconds(offsetSeconds), Now));
        }

        [TestMethod]
        public void RelativeShortOfAMissingDateIsEmpty()
        {
            Assert.AreEqual("", RelativeTime.Short(DateTimeOffset.MinValue, Now));
        }

        [TestMethod]
        [DataRow(-1d, "Ended")]
        [DataRow(30d, "1m left")]
        [DataRow(90 * 60d, "1h left")]
        [DataRow(2 * 86400d + 10, "2d left")]
        public void PollRemaining(double offsetSeconds, string expected)
        {
            Assert.AreEqual(expected, RelativeTime.Remaining(Now.AddSeconds(offsetSeconds), Now));
        }
    }
}
