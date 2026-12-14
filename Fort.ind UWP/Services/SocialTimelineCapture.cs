using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialTimelineChannel
    {
        private SocialTimelineChannel(string channel, JObject parameters)
        {
            Channel = channel;
            Parameters = parameters;
            Key = channel + "|" + JsonText.Write(parameters);
        }

        public string Channel { get; }

        public JObject Parameters { get; }

        public string Key { get; }

        public static SocialTimelineChannel For(SocialTimeline timeline, string sourceId, SocialTimelineFilter filter)
        {
            var parameters = new JObject();
            string channel;
            switch (timeline)
            {
                case SocialTimeline.Home:
                    channel = "homeTimeline";
                    break;
                case SocialTimeline.Social:
                    channel = "hybridTimeline";
                    break;
                case SocialTimeline.Local:
                    channel = "localTimeline";
                    break;
                case SocialTimeline.Global:
                    channel = "globalTimeline";
                    break;
                case SocialTimeline.List:
                    if (string.IsNullOrEmpty(sourceId)) return null;
                    channel = "userList";
                    parameters.Add("listId", new JValue(sourceId));
                    break;
                case SocialTimeline.Antenna:
                    if (string.IsNullOrEmpty(sourceId)) return null;
                    channel = "antenna";
                    parameters.Add("antennaId", new JValue(sourceId));
                    break;
                default:
                    return null;
            }

            (filter ?? SocialTimelineFilter.Default).AddChannelParams(parameters, timeline);
            return new SocialTimelineChannel(channel, parameters);
        }
    }

    public sealed class SocialTimelineNoteEventArgs : EventArgs
    {
        public SocialTimelineNoteEventArgs(string key, SocialNote note)
        {
            Key = key;
            Note = note;
        }

        public string Key { get; }

        public SocialNote Note { get; }
    }

    public sealed class SocialTimelineWatch : IDisposable
    {
        private SocialTimelineChannel _channel;

        private bool _disposed;

        internal SocialTimelineWatch()
        {
        }

        public string Key
        {
            get { return _channel == null ? null : _channel.Key; }
        }

        public void Set(SocialTimelineChannel channel)
        {
            if (_disposed) return;
            if (string.Equals(Key, channel == null ? null : channel.Key, StringComparison.Ordinal)) return;

            var previous = _channel;
            _channel = channel;
            SocialTimelineCapture.Change(channel, previous);
        }

        public void Dispose()
        {
            if (_disposed) return;

            Set(null);
            _disposed = true;
        }
    }

    public static class SocialTimelineCapture
    {
        private static readonly object s_lock = new object();

        private static readonly Dictionary<string, int> s_counts = new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly Dictionary<string, SocialTimelineChannel> s_channels =
            new Dictionary<string, SocialTimelineChannel>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> s_channelIds = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> s_channelOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly SocialStreamKeeper s_stream =
            new SocialStreamKeeper(s_lock, "SocialTimelineCapture", null, () => s_counts.Count > 0 && Enabled,
                                   TimeSpan.FromSeconds(AppConstants.SocialTimelineCaptureLingerSeconds))
            {
                Attach = stream => stream.ChannelMessageReceived += OnChannelMessage,
                Detach = stream => stream.ChannelMessageReceived -= OnChannelMessage,
                Connected = OnConnected,
                Dropped = ForgetChannels
            };

        public static event EventHandler<SocialTimelineNoteEventArgs> NoteArrived;

        public static event EventHandler Reconnected;

        public static event EventHandler EnabledChanged;

        public static bool Enabled
        {
            get { return AppSettings.ReadBool(AppConstants.SettingSocialLiveTimelines, true); }
            set
            {
                if (value == Enabled) return;

                AppSettings.Write(AppConstants.SettingSocialLiveTimelines, value);
                ApplyEnabled(value);

                try
                {
                    EnabledChanged?.Invoke(null, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialTimelineCapture: an EnabledChanged handler failed", ex);
                }
            }
        }

        public static void Initialize()
        {
            s_stream.FollowAccount();
        }

        public static SocialTimelineWatch Watch()
        {
            return new SocialTimelineWatch();
        }

        public static void OnSuspending()
        {
            s_stream.Suspend();
        }

        public static void OnResuming()
        {
            s_stream.Resume();
        }

        private static void ApplyEnabled(bool enabled)
        {
            if (!enabled)
            {
                s_stream.Stop();
                return;
            }

            bool start;
            lock (s_lock)
            {
                s_stream.OnDemandChanged();
                start = s_stream.NeedsStart;
            }

            if (start) s_stream.Start();
        }

        internal static void Change(SocialTimelineChannel added, SocialTimelineChannel removed)
        {
            SocialStream stream;
            SocialTimelineChannel join = null;
            string leaveChannel = null;
            bool start;
            int idleTicket;

            lock (s_lock)
            {
                stream = s_stream.Live;

                if (added != null)
                {
                    int count;
                    s_counts.TryGetValue(added.Key, out count);
                    s_counts[added.Key] = count + 1;
                    if (count == 0)
                    {
                        s_channels[added.Key] = added;
                        join = added;
                    }
                }

                if (removed != null)
                {
                    int count;
                    if (s_counts.TryGetValue(removed.Key, out count))
                    {
                        if (count <= 1)
                        {
                            s_counts.Remove(removed.Key);
                            s_channels.Remove(removed.Key);
                            string channelId;
                            if (s_channelIds.TryGetValue(removed.Key, out channelId))
                            {
                                s_channelIds.Remove(removed.Key);
                                s_channelOwners.Remove(channelId);
                                leaveChannel = channelId;
                            }
                        }
                        else
                        {
                            s_counts[removed.Key] = count - 1;
                        }
                    }
                }

                idleTicket = s_stream.OnDemandChanged();
                start = s_stream.NeedsStart;
            }

            if (stream != null)
            {
                if (join != null) Join(stream, join);
                if (leaveChannel != null) Disconnect(stream, leaveChannel);
            }

            if (start) s_stream.Start();
            s_stream.CloseWhenIdle(idleTicket);
        }

        private static void Join(SocialStream stream, SocialTimelineChannel channel)
        {
            string channelId;
            lock (s_lock)
            {
                if (!s_channelIds.TryGetValue(channel.Key, out channelId))
                {
                    channelId = Guid.NewGuid().ToString("N");
                    s_channelIds[channel.Key] = channelId;
                    s_channelOwners[channelId] = channel.Key;
                }
            }

            JObject body = new JObject();
            body.Add("channel", new JValue(channel.Channel));
            body.Add("id", new JValue(channelId));
            body.Add("params", channel.Parameters.DeepClone());
            Send(stream, "connect", body);
        }

        private static void Disconnect(SocialStream stream, string channelId)
        {
            JObject body = new JObject();
            body.Add("id", new JValue(channelId));
            Send(stream, "disconnect", body);
        }

        private static async void Send(SocialStream stream, string type, JObject body)
        {
            try
            {
                await stream.SendAsync(type, body);
            }
            catch (Exception ex)
            {
                AppLog.Error($"SocialTimelineCapture: could not send {type}", ex);
            }
        }

        private static Action OnConnected(SocialStream stream, bool reconnected)
        {
            s_channelIds.Clear();
            s_channelOwners.Clear();
            var channels = new List<SocialTimelineChannel>(s_channels.Values);

            return () =>
            {
                foreach (var channel in channels)
                {
                    Join(stream, channel);
                }

                if (!reconnected) return;

                try
                {
                    Reconnected?.Invoke(null, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    AppLog.Error("SocialTimelineCapture: a Reconnected handler failed", ex);
                }
            };
        }

        private static void ForgetChannels()
        {
            s_channelIds.Clear();
            s_channelOwners.Clear();
        }

        private static void OnChannelMessage(object sender, SocialChannelEventArgs e)
        {
            try
            {
                if (!string.Equals(e.Type, "note", StringComparison.Ordinal)) return;

                string key;
                lock (s_lock)
                {
                    if (!s_channelOwners.TryGetValue(e.ChannelId, out key)) return;
                }

                var note = SocialNote.FromJsonValue(e.Body);
                if (note == null) return;

                NoteArrived?.Invoke(null, new SocialTimelineNoteEventArgs(key, note));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialTimelineCapture: could not handle a timeline note", ex);
            }
        }
    }
}
