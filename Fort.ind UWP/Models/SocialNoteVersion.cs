using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialNoteVersion
    {
        private SocialNoteVersion()
        {
        }

        public DateTimeOffset WrittenAt { get; private set; }

        public DateTimeOffset ReplacedAt { get; private set; }

        public string Text { get; private set; }

        public string Caption { get; private set; }

        public string DisplayText { get; private set; }

        public bool HasText
        {
            get { return !string.IsNullOrWhiteSpace(Text); }
        }

        public static SocialNoteVersion Current(SocialNote note)
        {
            if (note == null) return null;

            var editedAt = note.UpdatedAt.GetValueOrDefault(note.CreatedAt);
            return Create(editedAt, editedAt, note.Text,
                          LocalizedStrings.Format("SocialEditHistoryCurrentFormat", RelativeTime.Full(editedAt)));
        }

        public static IReadOnlyList<SocialNoteVersion> ListFromJson(JArray array)
        {
            var versions = new List<SocialNoteVersion>();
            if (array == null) return versions;

            versions.AddRange(array.OfType<JObject>().Select(value => FromJson(value)).Where(version => version != null));
            return versions;
        }

        private static SocialNoteVersion FromJson(JObject obj)
        {
            if (obj == null) return null;

            var written = SocialJson.Date(obj, "oldDate");
            var replaced = SocialJson.Date(obj, "updatedAt");
            if (written == DateTimeOffset.MinValue) written = replaced;

            return Create(written, replaced, SocialJson.String(obj, "text"),
                          LocalizedStrings.Format("SocialEditHistoryVersionFormat", RelativeTime.Full(written), RelativeTime.Full(replaced)));
        }

        private static SocialNoteVersion Create(DateTimeOffset written, DateTimeOffset replaced, string text, string caption)
        {
            return new SocialNoteVersion
            {
                WrittenAt = written,
                ReplacedAt = replaced,
                Text = text,
                Caption = caption,
                DisplayText = string.IsNullOrWhiteSpace(text) ? LocalizedStrings.Get("SocialEditHistoryNoText") : text
            };
        }
    }
}
