using System;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public enum SocialOnlineStatus
    {
        Unknown,
        Online,
        Active,
        Offline
    }

    public sealed class SocialInstance
    {
        private SocialInstance()
        {
        }

        public string Name { get; private set; }

        public string SoftwareName { get; private set; }

        public string FaviconUrl { get; private set; }

        public string IconUrl { get; private set; }

        public string ThemeColor { get; private set; }

        public Uri ImageUri
        {
            get { return WebLauncher.TryCreateFetchUri(FaviconUrl) ?? WebLauncher.TryCreateFetchUri(IconUrl); }
        }

        public bool ImageIsSvg
        {
            get
            {
                var uri = ImageUri;
                return uri != null && uri.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static SocialInstance FromJson(JObject obj)
        {
            if (obj == null) return null;

            var instance = new SocialInstance
            {
                Name = SocialJson.String(obj, "name"),
                SoftwareName = SocialJson.String(obj, "softwareName"),
                FaviconUrl = SocialJson.String(obj, "faviconUrl"),
                IconUrl = SocialJson.String(obj, "iconUrl"),
                ThemeColor = SocialJson.String(obj, "themeColor")
            };
            return string.IsNullOrWhiteSpace(instance.Name) && instance.ImageUri == null ? null : instance;
        }

        internal JObject ToJson()
        {
            var obj = new JObject();
            SocialJson.Put(obj, "name", Name);
            SocialJson.Put(obj, "softwareName", SoftwareName);
            SocialJson.Put(obj, "faviconUrl", FaviconUrl);
            SocialJson.Put(obj, "iconUrl", IconUrl);
            SocialJson.Put(obj, "themeColor", ThemeColor);
            return obj;
        }

        public string DisplayName(string host)
        {
            return string.IsNullOrWhiteSpace(Name) ? host ?? "" : MfmText.PlainName(Name).Trim();
        }
    }
}
