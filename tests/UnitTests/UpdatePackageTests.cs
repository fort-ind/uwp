using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class UpdatePackageTests
    {
        private const string MainEntry = "Fort.ind UWP_4.2.0.0_x64.msix";

        private const string FrameworkPublisher = "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";

        private string _folder;

        [TestInitialize]
        public void CreateFolder()
        {
            _folder = Path.Join(Path.GetTempPath(), "fort-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TestCleanup]
        public void DeleteFolder()
        {
            Directory.Delete(_folder, true);
        }

        private static byte[] Msix(string name = "fortind.desktopPreview", string publisher = "CN=koold", string version = "4.2.0.0",
                                   string architecture = "x64")
        {
            return Zip(("AppxManifest.xml",
                        "<Package xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\">" +
                        $"<Identity Name=\"{name}\" Publisher=\"{publisher}\" Version=\"{version}\" ProcessorArchitecture=\"{architecture}\"/>" +
                        "</Package>"));
        }

        private static byte[] Zip(params (string Name, string Text)[] entries)
        {
            return ZipBytes(entries.Select(entry => (entry.Name, System.Text.Encoding.UTF8.GetBytes(entry.Text))).ToArray());
        }

        private static byte[] ZipBytes(params (string Name, byte[] Content)[] entries)
        {
            using (var memory = new MemoryStream())
            {
                using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                {
                    foreach (var (name, content) in entries)
                    {
                        using (var stream = archive.CreateEntry(name).Open())
                        {
                            stream.Write(content, 0, content.Length);
                        }
                    }
                }

                return memory.ToArray();
            }
        }

        private string Save(byte[] content)
        {
            var path = Path.Join(_folder, "update.zip");
            File.WriteAllBytes(path, content);
            return path;
        }

        private UpdatePackage Unpack(byte[] zip, string architecture = "x64")
        {
            return UpdatePackage.Unpack(Save(zip), _folder, architecture, CancellationToken.None);
        }

        private static void AssertDamaged(Action action)
        {
            Assert.AreEqual(UpdateInstallFailure.Damaged, Assert.ThrowsExactly<UpdatePackageException>(action).Failure);
        }

        [TestMethod]
        public void UnpacksAReleaseZip()
        {
            var package = Unpack(ZipBytes(("Install.ps1", new byte[] { 1 }),
                                          ("Fort.ind UWP_4.2.0.0_x64.cer", new byte[] { 2 }),
                                          (MainEntry, Msix()),
                                          ("Dependencies/x64/Microsoft.UI.Xaml.2.7.appx", new byte[] { 3 }),
                                          ("Dependencies/x64/Microsoft.VCLibs.x64.14.00.appx", new byte[] { 4 })));

            Assert.AreEqual("fortind.desktopPreview", package.Name);
            Assert.AreEqual("CN=koold", package.Publisher);
            Assert.AreEqual("x64", package.Architecture);
            Assert.AreEqual(new Version(4, 2, 0, 0), package.Version);
            Assert.AreEqual(Path.Join(_folder, "app.msix"), package.MainPath);
            Assert.HasCount(2, package.DependencyPaths);
            Assert.IsTrue(package.DependencyPaths.All(File.Exists));
            Assert.IsFalse(Directory.GetFiles(_folder).Any(path => path.EndsWith(".ps1", StringComparison.Ordinal) || path.EndsWith(".cer", StringComparison.Ordinal)));
        }

        [TestMethod]
        public void ReopensWhatItUnpacked()
        {
            Unpack(ZipBytes((MainEntry, Msix()), ("Dependencies\\x64\\Microsoft.UI.Xaml.2.7.appx", new byte[] { 3 })));

            var reopened = UpdatePackage.Open(_folder);

            Assert.AreEqual(new Version(4, 2, 0, 0), reopened.Version);
            Assert.HasCount(1, reopened.DependencyPaths);
        }

        [TestMethod]
        public void SkipsDependenciesForOtherArchitectures()
        {
            var package = Unpack(ZipBytes((MainEntry, Msix()),
                                          ("Dependencies/arm/Microsoft.UI.Xaml.2.7.appx", new byte[] { 3 }),
                                          ("Dependencies/neutral.appx", new byte[] { 4 })));

            Assert.HasCount(1, package.DependencyPaths);
        }

        [TestMethod]
        public void NeverWritesOutsideItsFolder()
        {
            Unpack(ZipBytes((MainEntry, Msix()), ("Dependencies/x64/../../../escaped.appx", new byte[] { 3 })));

            Assert.IsFalse(File.Exists(Path.Join(_folder, "..", "escaped.appx")));
            Assert.HasCount(2, Directory.GetFiles(_folder));
        }

        [TestMethod]
        public void RefusesZipsThatAreNotARelease()
        {
            AssertDamaged(() => Unpack(new byte[] { 1, 2, 3 }));
            AssertDamaged(() => Unpack(ZipBytes(("readme.txt", new byte[] { 1 }))));
            AssertDamaged(() => Unpack(ZipBytes((MainEntry, Msix()), ("other.msix", Msix()))));
            AssertDamaged(() => Unpack(ZipBytes((MainEntry, new byte[] { 1, 2, 3 }))));
            AssertDamaged(() => Unpack(ZipBytes((MainEntry, Zip(("other.xml", "<a/>"))))));
            AssertDamaged(() => Unpack(ZipBytes((MainEntry, Zip(("AppxManifest.xml", "<Package>"))))));
            AssertDamaged(() => Unpack(ZipBytes((MainEntry, Zip(("AppxManifest.xml", "<Package/>"))))));
        }

        [TestMethod]
        public void OpeningAMissingOrEmptyFolderIsDamage()
        {
            AssertDamaged(() => UpdatePackage.Open(_folder));
            AssertDamaged(() => UpdatePackage.Open(Path.Join(_folder, "gone")));
        }

        [TestMethod]
        public void StopsWhenCancelled()
        {
            var zip = Save(ZipBytes((MainEntry, Msix())));

            Assert.ThrowsExactly<OperationCanceledException>(() => UpdatePackage.Unpack(zip, _folder, "x64", new CancellationToken(true)));
        }

        [TestMethod]
        public void VerifiesSizeAndDigest()
        {
            var content = new byte[] { 1, 2, 3, 4 };
            var path = Save(content);
            var digest = "sha256:" + Convert.ToHexString(SHA256.HashData(content));

            UpdatePackage.Verify(path, 4, digest);
            UpdatePackage.Verify(path, 4, digest.ToLowerInvariant());
            UpdatePackage.Verify(path, 4, null);

            AssertDamaged(() => UpdatePackage.Verify(path, 5, digest));
            AssertDamaged(() => UpdatePackage.Verify(path, 4, "sha256:" + new string('0', 64)));
        }

        private static InstalledFramework Framework(string name, string version, string publisher = FrameworkPublisher, string architecture = "x64")
        {
            return new InstalledFramework(name, publisher, architecture, new Version(version));
        }

        [TestMethod]
        public void HandsOverOnlyTheFrameworksThatAreMissing()
        {
            var package = Unpack(ZipBytes((MainEntry, Msix()),
                                          ("Dependencies/x64/a.appx", Msix("Microsoft.VCLibs.140.00", FrameworkPublisher, "14.0.33519.0")),
                                          ("Dependencies/x64/b.appx", Msix("Microsoft.UI.Xaml.2.7", FrameworkPublisher, "7.2208.15002.0"))));

            Assert.IsEmpty(package.DependenciesMissingFrom(new[]
            {
                Framework("Microsoft.VCLibs.140.00", "14.0.33519.0"),
                Framework("Microsoft.UI.Xaml.2.7", "7.2409.9001.0")
            }));

            var missing = package.DependenciesMissingFrom(new[]
            {
                Framework("Microsoft.VCLibs.140.00", "14.0.30704.0"),
                Framework("Microsoft.UI.Xaml.2.7", "7.2409.9001.0")
            });
            Assert.HasCount(1, missing);
            Assert.AreEqual(Path.Join(_folder, "dependency-0.appx"), missing[0]);

            Assert.HasCount(2, package.DependenciesMissingFrom(Array.Empty<InstalledFramework>()));
        }

        [TestMethod]
        public void AnotherPublisherOrArchitectureDoesNotCountAsInstalled()
        {
            var package = Unpack(ZipBytes((MainEntry, Msix()),
                                          ("Dependencies/x64/a.appx", Msix("Microsoft.VCLibs.140.00", FrameworkPublisher, "14.0.33519.0"))));

            Assert.HasCount(1, package.DependenciesMissingFrom(new[] { Framework("Microsoft.VCLibs.140.00", "14.0.33519.0", "CN=someone") }));
            Assert.HasCount(1, package.DependenciesMissingFrom(new[] { Framework("Microsoft.VCLibs.140.00", "14.0.33519.0", architecture: "x86") }));
        }

        [TestMethod]
        public void AFrameworkThatCannotBeReadIsLeftToWindows()
        {
            var package = Unpack(ZipBytes((MainEntry, Msix()), ("Dependencies/x64/a.appx", new byte[] { 3 })));

            Assert.HasCount(1, package.DependenciesMissingFrom(new[] { Framework("Microsoft.VCLibs.140.00", "14.0.33519.0") }));
        }

        [TestMethod]
        public void OnlyUpgradesTheSameAppFromTheSamePublisher()
        {
            var package = Unpack(ZipBytes((MainEntry, Msix())));
            var installed = new Version(4, 1, 0, 0);

            Assert.IsTrue(package.Upgrades("fortind.desktopPreview", "CN=koold", "x64", installed));

            Assert.IsFalse(package.Upgrades("fortind.desktopPreview", "CN=fort.ind", "x64", installed));
            Assert.IsFalse(package.Upgrades("someone.else", "CN=koold", "x64", installed));
            Assert.IsFalse(package.Upgrades("fortind.desktopPreview", "CN=koold", "arm64", installed));
            Assert.IsFalse(package.Upgrades("fortind.desktopPreview", "CN=koold", "x64", new Version(4, 2, 0, 0)));
            Assert.IsFalse(package.Upgrades("fortind.desktopPreview", "CN=koold", "x64", null));
        }
    }
}
