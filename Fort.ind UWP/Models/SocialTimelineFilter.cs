using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public enum SocialTimelineOption
    {
        Renotes,
        Replies,
        Quotes,
        NonPublic,
        MediaOnly,
        Bots
    }

    public sealed class SocialTimelineFilter
    {
        private static readonly SocialTimelineOption[] s_none = new SocialTimelineOption[0];

        private static readonly SocialTimelineOption[] s_home =
        {
            SocialTimelineOption.Renotes, SocialTimelineOption.MediaOnly, SocialTimelineOption.Bots
        };

        private static readonly SocialTimelineOption[] s_following =
        {
            SocialTimelineOption.Replies, SocialTimelineOption.Quotes, SocialTimelineOption.NonPublic,
            SocialTimelineOption.MediaOnly, SocialTimelineOption.Bots
        };

        private static readonly SocialTimelineOption[] s_localOrSocial =
        {
            SocialTimelineOption.Renotes, SocialTimelineOption.Replies, SocialTimelineOption.MediaOnly, SocialTimelineOption.Bots
        };

        private static readonly SocialTimelineOption[] s_list =
        {
            SocialTimelineOption.Renotes, SocialTimelineOption.MediaOnly
        };

        public static readonly SocialTimelineFilter Default = new SocialTimelineFilter(new HashSet<SocialTimelineOption>
        {
            SocialTimelineOption.Renotes, SocialTimelineOption.Bots
        });

        private readonly HashSet<SocialTimelineOption> _on;

        private SocialTimelineFilter(HashSet<SocialTimelineOption> on)
        {
            _on = on;
        }

        public bool Has(SocialTimelineOption option)
        {
            return _on.Contains(option);
        }

        public static IReadOnlyList<SocialTimelineOption> OptionsFor(SocialTimeline timeline)
        {
            switch (timeline)
            {
                case SocialTimeline.Home: return s_home;
                case SocialTimeline.Following: return s_following;
                case SocialTimeline.Local:
                case SocialTimeline.Social: return s_localOrSocial;
                case SocialTimeline.Global: return s_home;
                case SocialTimeline.List: return s_list;
                default: return s_none;
            }
        }

        public static bool Supports(SocialTimeline timeline, SocialTimelineOption option)
        {
            return OptionsFor(timeline).Contains(option);
        }

        public SocialTimelineFilter With(SocialTimelineOption option, bool on)
        {
            var next = new HashSet<SocialTimelineOption>(_on);
            if (on)
            {
                next.Add(option);
                if (option == SocialTimelineOption.MediaOnly) next.Remove(SocialTimelineOption.Replies);
                else if (option == SocialTimelineOption.Replies) next.Remove(SocialTimelineOption.MediaOnly);
            }
            else
            {
                next.Remove(option);
            }

            return new SocialTimelineFilter(next);
        }

        public bool IsDefaultFor(SocialTimeline timeline)
        {
            return OptionsFor(timeline).All(option => Has(option) == Default.Has(option));
        }

        public static SocialTimelineFilter Load(SocialTimeline timeline)
        {
            if (OptionsFor(timeline).Count == 0) return Default;

            var stored = AppSettings.ReadString(AppConstants.SettingSocialTimelineFilterPrefix + timeline, null);
            if (stored == null) return Default;

            var on = new HashSet<SocialTimelineOption>();
            foreach (var part in stored.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                SocialTimelineOption option;
                if (Enum.TryParse(part.Trim(), out option)) on.Add(option);
            }

            if (on.Contains(SocialTimelineOption.MediaOnly)) on.Remove(SocialTimelineOption.Replies);
            return new SocialTimelineFilter(on);
        }

        public static void Save(SocialTimeline timeline, SocialTimelineFilter filter)
        {
            if (filter == null || OptionsFor(timeline).Count == 0) return;

            AppSettings.Write(AppConstants.SettingSocialTimelineFilterPrefix + timeline,
                              string.Join(",", filter._on.OrderBy(option => (int)option).Select(option => option.ToString())));
        }

        public void AddTo(JObject body, SocialTimeline timeline)
        {
            switch (timeline)
            {
                case SocialTimeline.Following:
                    body.Add("includeReplies", new JValue(Has(SocialTimelineOption.Replies)));
                    body.Add("includeQuotes", new JValue(Has(SocialTimelineOption.Quotes)));
                    body.Add("includeNonPublic", new JValue(Has(SocialTimelineOption.NonPublic)));
                    body.Add("filesOnly", new JValue(Has(SocialTimelineOption.MediaOnly)));
                    body.Add("includeBots", new JValue(Has(SocialTimelineOption.Bots)));
                    break;
                case SocialTimeline.Antenna:
                    break;
                default:
                    AddChannelParams(body, timeline);
                    break;
            }
        }

        public void AddChannelParams(JObject body, SocialTimeline timeline)
        {
            foreach (var option in OptionsFor(timeline))
            {
                switch (option)
                {
                    case SocialTimelineOption.Renotes:
                        body.Add("withRenotes", new JValue(Has(option)));
                        break;
                    case SocialTimelineOption.Replies:
                        body.Add("withReplies", new JValue(Has(option)));
                        break;
                    case SocialTimelineOption.MediaOnly:
                        body.Add("withFiles", new JValue(Has(option)));
                        break;
                    case SocialTimelineOption.Bots:
                        body.Add("withBots", new JValue(Has(option)));
                        break;
                }
            }
        }

        public bool Accepts(SocialTimeline timeline, SocialNote note)
        {
            if (note == null) return false;

            var options = OptionsFor(timeline);
            if (options.Contains(SocialTimelineOption.MediaOnly) && Has(SocialTimelineOption.MediaOnly) && note.FileIds.Count == 0)
            {
                return false;
            }

            if (options.Contains(SocialTimelineOption.Bots) && !Has(SocialTimelineOption.Bots) && note.User != null && note.User.IsBot)
            {
                return false;
            }

            return !options.Contains(SocialTimelineOption.Renotes) || Has(SocialTimelineOption.Renotes) || !note.IsPureRenote;
        }
    }
}
