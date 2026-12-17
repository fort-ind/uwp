using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class UpdateReleaseTests
    {
        private const string Download = "https://github.com/fort-ind/uwp/releases/download/4.1/";

        private static string Asset(string name, string url = null, string state = "uploaded")
        {
            return $"{{\"name\":\"{name}\",\"state\":\"{state}\",\"size\":19859917,\"digest\":\"sha256:1b9ac2\"," +
                   $"\"browser_download_url\":\"{url ?? Download + name}\"}}";
        }

        private static string Release(string tag, string extra, params string[] assets)
        {
            return $"{{\"tag_name\":\"{tag}\",{extra}\"assets\":[{string.Join(",", assets)}]}}";
        }

        private static string Published()
        {
            return Release("4.1", "\"draft\":false,\"prerelease\":false,",
                           Asset("ARM64-Release-v4.1.0.0.zip"),
                           Asset("x64-Release-v4.1.0.0.zip"),
                           Asset("x86-Release-v4.1.0.0.zip"));
        }

        [TestMethod]
        public void ReadsTheRealReleaseShape()
        {
            var release = UpdateRelease.Parse(Published());

            Assert.AreEqual(new Version(4, 1, 0, 0), release.Version);
            Assert.HasCount(3, release.Assets);

            var package = release.PackageFor("x64");
            Assert.AreEqual("x64-Release-v4.1.0.0.zip", package.Name);
            Assert.AreEqual(Download + "x64-Release-v4.1.0.0.zip", package.Url);
            Assert.AreEqual(19859917L, package.Size);
            Assert.AreEqual("sha256:1b9ac2", package.Digest);
        }

        [TestMethod]
        [DataRow("x86", "x86-Release-v4.1.0.0.zip")]
        [DataRow("x64", "x64-Release-v4.1.0.0.zip")]
        [DataRow("arm64", "ARM64-Release-v4.1.0.0.zip")]
        public void PicksTheZipForTheArchitecture(string architecture, string expected)
        {
            Assert.AreEqual(expected, UpdateRelease.Parse(Published()).PackageFor(architecture).Name);
        }

        [TestMethod]
        [DataRow("arm")]
        [DataRow("")]
        [DataRow(null)]
        public void OffersNothingForAnArchitectureWithoutAZip(string architecture)
        {
            Assert.IsNull(UpdateRelease.Parse(Published()).PackageFor(architecture));
        }

        [TestMethod]
        [DataRow("arm", "ARM-Release-v4.2.0.0.zip")]
        [DataRow("arm64", "ARM64-Release-v4.2.0.0.zip")]
        public void TellsArmFromArm64(string architecture, string expected)
        {
            var release = UpdateRelease.Parse(Release("4.2", "", Asset("ARM64-Release-v4.2.0.0.zip"), Asset("ARM-Release-v4.2.0.0.zip")));

            Assert.AreEqual(expected, release.PackageFor(architecture).Name);
        }

        [TestMethod]
        public void AssetNamesBeatTheTag()
        {
            var release = UpdateRelease.Parse(Release("2.2", "", Asset("x64-Release-v2.2.11.0.zip")));

            Assert.AreEqual(new Version(2, 2, 11, 0), release.Version);
        }

        [TestMethod]
        [DataRow("v3.0.1", "3.0.1.0")]
        [DataRow("4.1", "4.1.0.0")]
        [DataRow("4.2.0-rc", "4.2.0.0")]
        public void FallsBackToTheTag(string tag, string expected)
        {
            Assert.AreEqual(Version.Parse(expected), UpdateRelease.Parse(Release(tag, "")).Version);
        }

        [TestMethod]
        public void SkipsAnOlderZipLeftInTheRelease()
        {
            var release = UpdateRelease.Parse(Release("4.2", "", Asset("x64-Release-v4.1.0.0.zip"), Asset("x64-Release-v4.2.0.0.zip")));

            Assert.AreEqual("x64-Release-v4.2.0.0.zip", release.PackageFor("x64").Name);
        }

        [TestMethod]
        public void SkipsHalfUploadedAssets()
        {
            var release = UpdateRelease.Parse(Release("4.2", "", Asset("x64-Release-v4.2.0.0.zip", state: "starter")));

            Assert.IsFalse(release.Assets.Any());
            Assert.IsNull(release.PackageFor("x64"));
        }

        [TestMethod]
        public void NeverFetchesOverPlainHttp()
        {
            var release = UpdateRelease.Parse(Release("4.2", "", Asset("x64-Release-v4.2.0.0.zip", "http://example.com/x64.zip")));

            Assert.IsNull(release.PackageFor("x64"));
        }

        [TestMethod]
        [DataRow("\"draft\":true,")]
        [DataRow("\"prerelease\":true,")]
        public void IgnoresDraftsAndPrereleases(string flag)
        {
            Assert.IsNull(UpdateRelease.Parse(Release("4.2", flag, Asset("x64-Release-v4.2.0.0.zip"))));
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("not json")]
        [DataRow("[]")]
        [DataRow("{}")]
        [DataRow("{\"tag_name\":\"latest\",\"assets\":null}")]
        public void GivesNothingForAnAnswerWithoutAVersion(string json)
        {
            Assert.IsNull(UpdateRelease.Parse(json));
        }
    }
}
