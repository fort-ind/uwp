using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Windows.System
{
    public static class Launcher
    {
        public static readonly List<Uri> Launched = new List<Uri>();

        public static Task<bool> LaunchUriAsync(Uri uri)
        {
            lock (Launched) Launched.Add(uri);
            return Task.FromResult(true);
        }
    }
}

namespace Windows.Globalization.DateTimeFormatting
{
    public sealed class DateTimeFormatter
    {
        private readonly string _pattern;

        public DateTimeFormatter(string formatTemplate)
        {
            switch (formatTemplate)
            {
                case "shortdate": _pattern = "yyyy-MM-dd"; break;
                case "shorttime": _pattern = "HH:mm"; break;
                case "longtime": _pattern = "HH:mm:ss"; break;
                default: throw new ArgumentException("No shim pattern for " + formatTemplate, nameof(formatTemplate));
            }
        }

        public string Format(DateTimeOffset value)
        {
            return value.ToString(_pattern, CultureInfo.InvariantCulture);
        }
    }
}

namespace Windows.Foundation.Collections
{
    public interface IPropertySet : IDictionary<string, object>
    {
    }

    public sealed class PropertySet : Dictionary<string, object>, IPropertySet
    {
        public PropertySet() : base(StringComparer.OrdinalIgnoreCase)
        {
        }
    }
}

namespace Windows.Storage
{
    public sealed class ApplicationData
    {
        public static ApplicationData Current { get; } = new ApplicationData();

        public ApplicationDataContainer LocalSettings { get; } = new ApplicationDataContainer();
    }

    public sealed class ApplicationDataContainer
    {
        public Windows.Foundation.Collections.IPropertySet Values { get; } = new Windows.Foundation.Collections.PropertySet();
    }
}

namespace Windows.ApplicationModel
{
    public sealed class Package
    {
        public static Package Current
        {
            get { throw new InvalidOperationException("The test host has no package identity."); }
        }

        public PackageId Id { get; } = new PackageId();
    }

    public sealed class PackageId
    {
        public PackageVersion Version { get; } = new PackageVersion();
    }

    public struct PackageVersion
    {
        public ushort Major;
        public ushort Minor;
        public ushort Build;
        public ushort Revision;
    }
}

namespace Windows.UI.Core
{
    public sealed class CoreWindow
    {
        public static CoreWindow GetForCurrentThread()
        {
            return null;
        }
    }
}

namespace Windows.ApplicationModel.Resources
{
    public sealed class ResourceLoader
    {
        private static readonly Lazy<Dictionary<string, string>> s_strings =
            new Lazy<Dictionary<string, string>>(Load);

        public static ResourceLoader GetForCurrentView()
        {
            throw new InvalidOperationException("The shim has no view; LocalizedStrings should take the view-independent path.");
        }

        public static ResourceLoader GetForViewIndependentUse()
        {
            return new ResourceLoader();
        }

        public string GetString(string resource)
        {
            string value;
            return s_strings.Value.TryGetValue(resource.Replace('/', '.'), out value) ? value : "";
        }

        public static IReadOnlyDictionary<string, string> All
        {
            get { return s_strings.Value; }
        }

        private static Dictionary<string, string> Load()
        {
            using (var stream = typeof(ResourceLoader).GetTypeInfo().Assembly.GetManifestResourceStream("Resources.resw"))
            {
                if (stream == null) throw new InvalidOperationException("Resources.resw is not embedded in the linked sources.");
                return XDocument.Load(stream)
                    .Root
                    .Elements("data")
                    .ToDictionary(data => (string)data.Attribute("name"),
                                  data => (string)data.Element("value") ?? "",
                                  StringComparer.Ordinal);
            }
        }
    }
}
