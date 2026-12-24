using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace Fort.ind_UWP
{
    public sealed class UpdatePackageException : Exception
    {
        public UpdatePackageException(UpdateInstallFailure failure, string message) : base(message)
        {
            Failure = failure;
        }

        public UpdateInstallFailure Failure { get; private set; }
    }

    public sealed class InstalledFramework
    {
        public InstalledFramework(string name, string publisher, string architecture, Version version)
        {
            Name = name;
            Publisher = publisher;
            Architecture = architecture;
            Version = version;
        }

        public string Name { get; private set; }

        public string Publisher { get; private set; }

        public string Architecture { get; private set; }

        public Version Version { get; private set; }
    }

    public sealed class UpdatePackage
    {
        private const string MainFileName = "app";

        private const string DependencyFilePrefix = "dependency-";

        private const string DependencyFolderName = "Dependencies";

        private const string DigestPrefix = "sha256:";

        private UpdatePackage(string mainPath, IReadOnlyList<string> dependencyPaths, XElement identity)
        {
            MainPath = mainPath;
            DependencyPaths = dependencyPaths;
            Name = (string)identity.Attribute("Name");
            Publisher = (string)identity.Attribute("Publisher");
            Architecture = (string)identity.Attribute("ProcessorArchitecture");

            Version version;
            Version = Version.TryParse((string)identity.Attribute("Version") ?? "", out version) ? version : null;
        }

        public string MainPath { get; private set; }

        public IReadOnlyList<string> DependencyPaths { get; private set; }

        public string Name { get; private set; }

        public string Publisher { get; private set; }

        public string Architecture { get; private set; }

        public Version Version { get; private set; }

        public bool Upgrades(string name, string publisher, string architecture, Version installed)
        {
            return IsSamePackage(name, publisher, architecture) &&
                   Version != null &&
                   installed != null &&
                   Version > installed;
        }

        public IReadOnlyList<string> DependenciesMissingFrom(IReadOnlyCollection<InstalledFramework> installed)
        {
            return DependencyPaths.Where(path => !IsInstalled(path, installed)).ToList();
        }

        public static void Verify(string zipPath, long size, string digest)
        {
            using (var stream = File.OpenRead(zipPath))
            {
                if (size > 0 && stream.Length != size)
                {
                    throw Damaged($"the download is {stream.Length} bytes, GitHub listed {size}");
                }

                if (digest == null || !digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase)) return;

                using (var sha = SHA256.Create())
                {
                    var actual = string.Concat(sha.ComputeHash(stream).Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
                    if (!string.Equals(actual, digest.Substring(DigestPrefix.Length), StringComparison.OrdinalIgnoreCase))
                    {
                        throw Damaged($"the download's SHA-256 is {actual}, GitHub listed {digest}");
                    }
                }
            }
        }

        public static UpdatePackage Unpack(string zipPath, string folder, string architecture, CancellationToken token)
        {
            try
            {
                using (var stream = File.OpenRead(zipPath))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    var packages = archive.Entries.Where(entry => IsPackageFile(entry.FullName)).ToList();

                    var main = packages.Where(entry => FolderOf(entry.FullName).Length == 0).ToList();
                    if (main.Count != 1) throw Damaged($"the zip holds {main.Count} app packages, expected one");

                    Extract(main[0], folder, MainFileName, token);

                    var index = 0;
                    foreach (var dependency in packages.Where(entry => IsDependencyFor(entry.FullName, architecture)))
                    {
                        Extract(dependency, folder, DependencyFilePrefix + index.ToString(CultureInfo.InvariantCulture), token);
                        index++;
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                throw Damaged("the zip could not be read: " + ex.Message);
            }

            return Open(folder);
        }

        public static UpdatePackage Open(string folder)
        {
            if (!Directory.Exists(folder)) throw Damaged("the update folder is gone");

            var files = Directory.GetFiles(folder).Where(IsPackageFile).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();

            var main = files.FirstOrDefault(path => string.Equals(Path.GetFileNameWithoutExtension(path), MainFileName, StringComparison.OrdinalIgnoreCase));
            if (main == null) throw Damaged("the update folder has no app package");

            var dependencies = files.Where(path => Path.GetFileName(path).StartsWith(DependencyFilePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

            return new UpdatePackage(main, dependencies, ReadIdentity(main));
        }

        private static bool IsInstalled(string dependencyPath, IReadOnlyCollection<InstalledFramework> installed)
        {
            UpdatePackage dependency;
            try
            {
                dependency = new UpdatePackage(dependencyPath, Array.Empty<string>(), ReadIdentity(dependencyPath));
            }
            catch (UpdatePackageException)
            {
                return false;
            }

            return dependency.Version != null &&
                   installed.Any(framework => dependency.IsSamePackage(framework.Name, framework.Publisher, framework.Architecture) &&
                                              framework.Version != null &&
                                              framework.Version >= dependency.Version);
        }

        private bool IsSamePackage(string name, string publisher, string architecture)
        {
            return string.Equals(Name, name, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(Publisher, publisher, StringComparison.Ordinal) &&
                   string.Equals(Architecture, architecture, StringComparison.OrdinalIgnoreCase);
        }

        private static XElement ReadIdentity(string packagePath)
        {
            try
            {
                using (var stream = File.OpenRead(packagePath))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    var manifest = archive.GetEntry("AppxManifest.xml");
                    if (manifest == null) throw Damaged("the app package has no manifest");

                    using (var content = manifest.Open())
                    using (var reader = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                    {
                        var root = XDocument.Load(reader).Root;
                        var identity = root.Elements().FirstOrDefault(element => element.Name.LocalName == "Identity");
                        if (identity == null) throw Damaged("the app package's manifest has no identity");

                        return identity;
                    }
                }
            }
            catch (InvalidDataException ex)
            {
                throw Damaged("the app package could not be read: " + ex.Message);
            }
            catch (XmlException ex)
            {
                throw Damaged("the app package's manifest could not be read: " + ex.Message);
            }
        }

        private static void Extract(ZipArchiveEntry entry, string folder, string name, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            using (var source = entry.Open())
            using (var target = File.Create(PathJoin.Of(folder, name + ExtensionOf(entry.FullName))))
            {
                source.CopyTo(target);
            }
        }

        private static bool IsPackageFile(string path)
        {
            return ExtensionOf(path) != null;
        }

        private static string ExtensionOf(string path)
        {
            if (path.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)) return ".msix";
            return path.EndsWith(".appx", StringComparison.OrdinalIgnoreCase) ? ".appx" : null;
        }

        private static bool IsDependencyFor(string path, string architecture)
        {
            var folder = FolderOf(path);
            return string.Equals(folder, DependencyFolderName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(folder, DependencyFolderName + "/" + architecture, StringComparison.OrdinalIgnoreCase);
        }

        private static string FolderOf(string path)
        {
            var normalized = path.Replace('\\', '/');
            var slash = normalized.LastIndexOf('/');
            return slash < 0 ? "" : normalized.Substring(0, slash);
        }

        private static UpdatePackageException Damaged(string message)
        {
            return new UpdatePackageException(UpdateInstallFailure.Damaged, message);
        }
    }
}
