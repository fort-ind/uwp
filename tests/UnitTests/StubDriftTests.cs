using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class StubDriftTests
    {
        [TestMethod]
        public void InstanceHostMatchesTheApp()
        {
            var source = File.ReadAllText(RepoPaths.App(Path.Join("Services", "MisskeyAuthService.cs")));
            var match = Regex.Match(source, "const string InstanceHost = \"([^\"]+)\"");

            Assert.IsTrue(match.Success, "MisskeyAuthService.InstanceHost is no longer a const string");
            Assert.AreEqual(MisskeyAuthService.InstanceHost, match.Groups[1].Value, "The MisskeyAuthService stub's InstanceHost no longer matches the app's");
        }

        [TestMethod]
        public void AppLogStubOffersOnlyWhatTheRealOneHas()
        {
            var source = File.ReadAllText(RepoPaths.App(Path.Join("Helpers", "AppLog.cs")));
            var stubbed = typeof(AppLog)
                .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName)
                .Select(method => method.Name)
                .Where(name => name != "Clear")
                .Distinct()
                .ToList();

            var missing = stubbed.Where(name => !Regex.IsMatch(source, @"public static [\w<>\[\]]+ " + name + @"\(")).ToList();

            Assert.AreEqual(0, missing.Count, "The AppLog stub has members the app's AppLog lacks: " + string.Join(", ", missing));
        }
    }
}
