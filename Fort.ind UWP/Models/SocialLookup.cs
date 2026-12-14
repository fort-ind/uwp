using System;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public enum SocialLookupKind
    {
        Handle,
        Note,
        Link
    }

    public sealed class SocialLookupTarget
    {
        private const int MaxNameLength = 128;

        private static readonly Regex s_handle =
            new Regex(@"^@([A-Za-z0-9_][A-Za-z0-9_.\-]*)(?:@([A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)+))?$", RegexOptions.CultureInvariant);

        private SocialLookupTarget()
        {
        }

        public SocialLookupKind Kind { get; private set; }

        public string Username { get; private set; }

        public string Host { get; private set; }

        public string NoteId { get; private set; }

        public Uri Link { get; private set; }

        public bool IsRemote
        {
            get { return Kind == SocialLookupKind.Link || (Kind == SocialLookupKind.Handle && Host != null); }
        }

        public string Display
        {
            get
            {
                return Kind == SocialLookupKind.Handle
                       ? SocialLinks.FormatHandle(Username, Host)
                       : Link == null ? "" : Link.AbsoluteUri;
            }
        }

        public string FallbackUrl
        {
            get
            {
                switch (Kind)
                {
                    case SocialLookupKind.Handle: return SocialLinks.UserUrl(Username, Host);
                    case SocialLookupKind.Note: return SocialLinks.NoteUrl(NoteId);
                    default: return Link == null ? null : Link.AbsoluteUri;
                }
            }
        }

        public static SocialLookupTarget Parse(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;

            var text = query.Trim();
            if (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                var uri = WebLauncher.TryCreateWebUri(text);
                return uri == null ? null : FromLink(uri);
            }

            return FromHandle(text);
        }

        private static SocialLookupTarget FromHandle(string text)
        {
            var match = s_handle.Match(text);
            if (!match.Success || match.Groups[1].Value.Length > MaxNameLength) return null;

            var host = match.Groups[2].Success ? match.Groups[2].Value : null;
            if (host != null && string.Equals(host, MisskeyAuthService.InstanceHost, StringComparison.OrdinalIgnoreCase)) host = null;

            return new SocialLookupTarget { Kind = SocialLookupKind.Handle, Username = match.Groups[1].Value, Host = host };
        }

        private static SocialLookupTarget FromLink(Uri uri)
        {
            if (string.Equals(uri.Host, MisskeyAuthService.InstanceHost, StringComparison.OrdinalIgnoreCase))
            {
                var path = Uri.UnescapeDataString(uri.AbsolutePath ?? "");
                const string notesPrefix = "/notes/";
                if (path.StartsWith(notesPrefix, StringComparison.Ordinal))
                {
                    var id = path.Substring(notesPrefix.Length).TrimEnd('/');
                    if (id.Length > 0 && id.IndexOf('/') < 0)
                    {
                        return new SocialLookupTarget { Kind = SocialLookupKind.Note, NoteId = id, Link = uri };
                    }
                }

                if (path.StartsWith("/@", StringComparison.Ordinal))
                {
                    var handle = FromHandle(path.Substring(1).TrimEnd('/'));
                    if (handle != null)
                    {
                        handle.Link = uri;
                        return handle;
                    }
                }
            }

            return new SocialLookupTarget { Kind = SocialLookupKind.Link, Link = uri };
        }
    }

    public sealed class SocialLookupResult
    {
        private SocialLookupResult()
        {
        }

        public SocialUserDetail User { get; private set; }

        public SocialNote Note { get; private set; }

        public static SocialLookupResult FromJson(JObject obj)
        {
            if (obj == null) return null;

            var value = SocialJson.Object(obj, "object");
            switch (SocialJson.String(obj, "type"))
            {
                case "User":
                    {
                        var user = SocialUserDetail.FromJson(value);
                        return user == null || user.User == null ? null : new SocialLookupResult { User = user };
                    }
                case "Note":
                    {
                        var note = SocialNote.FromJson(value);
                        return note == null ? null : new SocialLookupResult { Note = note };
                    }
                default:
                    return null;
            }
        }
    }
}
