using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialWebhook
    {
        private SocialWebhook()
        {
        }

        public string Id { get; private set; }

        public string Name { get; private set; }

        public string Url { get; private set; }

        public string Secret { get; private set; }

        public IReadOnlyList<string> Events { get; private set; }

        public bool IsActive { get; private set; }

        public DateTimeOffset? LatestSentAt { get; private set; }

        public int? LatestStatus { get; private set; }

        public bool HasSent
        {
            get { return LatestSentAt.HasValue; }
        }

        public bool LastFailed
        {
            get
            {
                if (!LatestSentAt.HasValue) return false;

                var status = LatestStatus.GetValueOrDefault();
                return status < 200 || status > 299;
            }
        }

        public SocialWebhook WithActive(bool active)
        {
            var copy = (SocialWebhook)MemberwiseClone();
            copy.IsActive = active;
            return copy;
        }

        internal static SocialWebhook FromJson(JObject obj)
        {
            var id = SocialJson.String(obj, "id");
            if (string.IsNullOrEmpty(id)) return null;

            var events = SocialJson.Array(obj, "on");
            var sentAt = SocialJson.Date(obj, "latestSentAt");

            return new SocialWebhook
            {
                Id = id,
                Name = SocialJson.String(obj, "name") ?? "",
                Url = SocialJson.String(obj, "url") ?? "",
                Secret = SocialJson.String(obj, "secret") ?? "",
                Events = events == null
                         ? new List<string>()
                         : events.Where(value => value.Type == JTokenType.String).Select(value => (string)value).ToList(),
                IsActive = SocialJson.Bool(obj, "active").GetValueOrDefault(true),
                LatestSentAt = sentAt == DateTimeOffset.MinValue ? (DateTimeOffset?)null : sentAt,
                LatestStatus = SocialJson.Int(obj, "latestStatus")
            };
        }

        internal static IReadOnlyList<SocialWebhook> ListFromJson(JArray array)
        {
            return array.OfType<JObject>().Select(FromJson).Where(webhook => webhook != null).ToList();
        }
    }
}
