using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Windows.ApplicationModel.Resources;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class PlatformBackedTests
    {
        [TestInitialize]
        public void Reset()
        {
            AppLog.Clear();
        }

        [TestMethod]
        public void LocalizedStringsReadTheRealResw()
        {
            Assert.AreEqual("Just now", LocalizedStrings.Get("UnixTimeAgoNow"));
            Assert.AreEqual("5m ago", LocalizedStrings.Format("UnixTimeAgoMinutesFormat", 5));
        }

        [TestMethod]
        public void AMissingKeyComesBackAsTheKey()
        {
            Assert.AreEqual("No.Such.Key", LocalizedStrings.Get("No.Such.Key"));
        }

        [TestMethod]
        public void AMalformedPatternIsReturnedAndLogged()
        {
            var malformed = "[0 broken".Replace('[', '{');
            Assert.AreEqual(malformed, LocalizedStrings.FormatPattern(malformed, "Broken", 1));
            Assert.IsTrue(AppLog.Entries.Any(entry => entry.Contains("'Broken' has malformed placeholders")));
        }

        [TestMethod]
        public void EveryFormatStringInTheReswFormats()
        {
            var args = Enumerable.Range(0, 10).Select(i => (object)("arg" + i)).ToArray();
            var broken = ResourceLoader.All
                .Where(pair => pair.Key.EndsWith("Format", StringComparison.Ordinal))
                .Where(pair =>
                {
                    try
                    {
                        string.Format(pair.Value, args);
                        return false;
                    }
                    catch (FormatException)
                    {
                        return true;
                    }
                })
                .Select(pair => pair.Key + " = " + pair.Value)
                .ToList();

            Assert.AreEqual(0, broken.Count, string.Join(Environment.NewLine, broken));
        }

        [TestMethod]
        public void AppSettingsRoundTripAndFallBack()
        {
            AppSettings.Write("Test.Int", 5);
            AppSettings.Write("Test.Text", "not a bool");

            Assert.AreEqual(5, AppSettings.ReadInt("Test.Int", 0));
            Assert.IsTrue(AppSettings.ReadBool("Test.Text", true));
            Assert.AreEqual(7, AppSettings.ReadInt("Test.Missing", 7));
            Assert.IsTrue(AppSettings.Contains("Test.Int"));

            AppSettings.Remove("Test.Int");
            Assert.IsFalse(AppSettings.Contains("Test.Int"));
        }

        [TestMethod]
        public void AppSettingsReadsEnumsByName()
        {
            AppSettings.Write("Test.Enum", DayOfWeek.Friday.ToString());

            Assert.AreEqual(DayOfWeek.Friday, AppSettings.ReadEnum("Test.Enum", DayOfWeek.Monday));
            Assert.AreEqual(DayOfWeek.Monday, AppSettings.ReadEnum("Test.Missing", DayOfWeek.Monday));
        }
    }
}
