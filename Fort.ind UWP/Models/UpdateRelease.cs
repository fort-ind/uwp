using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class UpdateAsset
    {
        public UpdateAsset(string name, string url, long size, string digest)
        {
            Name = name;
            Url = url;
            Size = size;
            Digest = digest;
        }

        public string Name { get; private set; }

        public string Url { get; private set; }

        public long Size { get; private set; }

        public string Digest { get; private set; }
    }

    public sealed class UpdateRelease
    {
        private static readonly Regex s_packageVersionPattern =
            new Regex(@"(?<!\d)(?<!\d\.)(\d+)\.(\d+)\.(\d+)\.(\d+)(?!\.?\d)", RegexOptions.CultureInvariant);

        private UpdateRelease(Version version, IReadOnlyList<UpdateAsset> assets)
        {
            Version = version;
            Assets = assets;
        }

        public Version Version { get; private set; }

        public IReadOnlyList<UpdateAsset> Assets { get; private set; }

        public static UpdateRelease Parse(string json)
        {
            JObject release;
            if (!JsonText.TryParseObject(json, out release)) return null;

            if (JsonBoolean(release, "draft") || JsonBoolean(release, "prerelease")) return null;

            var assets = ReadAssets(release);

            var version = assets.Select(asset => TryParsePackageVersion(asset.Name))
                                .Where(parsed => parsed != null)
                                .OrderByDescending(parsed => parsed)
                                .FirstOrDefault()
                          ?? TryParseTagVersion(JsonString(release, "tag_name"));

            return version == null ? null : new UpdateRelease(version, assets);
        }

        public UpdateAsset PackageFor(string architecture)
        {
            if (string.IsNullOrEmpty(architecture)) return null;

            var token = new Regex("(?<![A-Za-z0-9])" + Regex.Escape(architecture) + "(?![A-Za-z0-9])",
                                  RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            return Assets.Where(asset => asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                                         token.IsMatch(asset.Name) &&
                                         Version.Equals(TryParsePackageVersion(asset.Name) ?? Version))
                         .FirstOrDefault(asset => WebLauncher.TryCreateFetchUri(asset.Url) != null);
        }

        private static List<UpdateAsset> ReadAssets(JObject release)
        {
            JToken assets;
            if (!release.TryGetValue("assets", out assets) || assets.Type != JTokenType.Array) return new List<UpdateAsset>();

            return ((JArray)assets).OfType<JObject>()
                                   .Where(IsUploaded)
                                   .Select(asset => new UpdateAsset(JsonString(asset, "name") ?? "",
                                                                    JsonString(asset, "browser_download_url"),
                                                                    JsonLong(asset, "size"),
                                                                    JsonString(asset, "digest")))
                                   .ToList();
        }

        private static bool IsUploaded(JObject asset)
        {
            var state = JsonString(asset, "state");
            return state == null || string.Equals(state, "uploaded", StringComparison.Ordinal);
        }

        private static Version TryParsePackageVersion(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;

            var match = s_packageVersionPattern.Match(assetName);
            if (!match.Success) return null;

            int major, minor, build, revision;
            if (!int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out major) ||
                !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out minor) ||
                !int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out build) ||
                !int.TryParse(match.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out revision))
            {
                return null;
            }

            return new Version(major, minor, build, revision);
        }

        private static Version TryParseTagVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;

            var text = tag.Trim().TrimStart('v', 'V');
            var dash = text.IndexOf('-');
            if (dash >= 0)
            {
                text = text.Substring(0, dash);
            }

            Version parsed;
            if (!Version.TryParse(text, out parsed)) return null;

            return new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0));
        }

        private static string JsonString(JObject obj, string key)
        {
            JToken value;
            if (!obj.TryGetValue(key, out value) || value.Type != JTokenType.String) return null;
            return (string)value;
        }

        private static long JsonLong(JObject obj, string key)
        {
            JToken value;
            if (!obj.TryGetValue(key, out value) || value.Type != JTokenType.Integer) return 0;
            return (long)value;
        }

        private static bool JsonBoolean(JObject obj, string key)
        {
            JToken value;
            if (!obj.TryGetValue(key, out value) || value.Type != JTokenType.Boolean) return false;
            return (bool)value;
        }
    }
}
