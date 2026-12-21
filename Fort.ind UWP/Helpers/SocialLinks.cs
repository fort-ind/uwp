using System;

namespace Fort.ind_UWP
{
    public static class SocialLinks
    {
        public static string InstanceUrl(string path)
        {
            return "https://" + MisskeyAuthService.InstanceHost + path;
        }

        public static string NoteUrl(string noteId)
        {
            if (string.IsNullOrWhiteSpace(noteId)) return null;
            return InstanceUrl("/notes/" + Uri.EscapeDataString(noteId));
        }

        public static string UserUrl(SocialUser user)
        {
            return user == null ? null : UserUrl(user.Username, user.Host);
        }

        public static string UserUrl(string username, string host)
        {
            if (string.IsNullOrWhiteSpace(username)) return null;

            var handle = "/@" + Uri.EscapeDataString(username);
            if (!string.IsNullOrWhiteSpace(host) && Uri.CheckHostName(host) != UriHostNameType.Unknown)
            {
                handle += "@" + host;
            }

            return InstanceUrl(handle);
        }

        public static string ProfileSettingsUrl()
        {
            return InstanceUrl("/settings/profile");
        }

        public static string TagUrl(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            return InstanceUrl("/tags/" + Uri.EscapeDataString(tag));
        }

        public static string SearchUrl(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;
            return InstanceUrl("/search?q=" + Uri.EscapeDataString(query.Trim()));
        }

        public static Uri StaticEmojiUri(string source)
        {
            var sourceUri = WebLauncher.TryCreateWebUri(source);
            if (sourceUri == null) return null;

            return WebLauncher.TryCreateFetchUri(InstanceUrl("/proxy/emoji.webp?url=" + Uri.EscapeDataString(sourceUri.AbsoluteUri) + "&emoji=1&static=1"));
        }

        public static string SmallPictureUrl(string url)
        {
            var source = WebLauncher.TryCreateWebUri(url);
            if (source == null) return null;

            if (source.AbsoluteUri.StartsWith(InstanceUrl("/proxy/"), StringComparison.OrdinalIgnoreCase))
            {
                source = ProxiedUri(source);
                if (source == null) return null;
            }

            return InstanceUrl("/proxy/static.webp?url=" + Uri.EscapeDataString(source.AbsoluteUri) + "&static=1");
        }

        private static Uri ProxiedUri(Uri proxy)
        {
            const string Prefix = "url=";
            foreach (var part in proxy.Query.TrimStart('?').Split('&'))
            {
                if (part.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    return WebLauncher.TryCreateWebUri(Uri.UnescapeDataString(part.Substring(Prefix.Length)));
                }
            }

            return null;
        }

        public static string FormatHandle(string username, string host)
        {
            if (string.IsNullOrWhiteSpace(username)) return "";
            return string.IsNullOrWhiteSpace(host) ? "@" + username : "@" + username + "@" + host;
        }
    }
}
