using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialChatWatch : IDisposable
    {
        private string _key;

        private bool _disposed;

        internal SocialChatWatch()
        {
        }

        public void Set(string key)
        {
            if (_disposed) return;
            if (string.IsNullOrEmpty(key)) key = null;
            if (string.Equals(_key, key, StringComparison.Ordinal)) return;

            var previous = _key;
            _key = key;
            SocialChatCapture.Change(key, previous);
        }

        public void MarkRead()
        {
            if (!_disposed && _key != null) SocialChatCapture.MarkRead(_key);
        }

        public void Rejoin()
        {
            if (!_disposed && _key != null) SocialChatCapture.Rejoin(_key);
        }

        public void Dispose()
        {
            if (_disposed) return;

            Set(null);
            _disposed = true;
            SocialChatCapture.Release();
        }
    }

    public static class SocialChatCapture
    {
        private const string MainChannel = "main";

        private const string ChatUserChannel = "chatUser";

        private const string ChatRoomChannel = "chatRoom";

        private static readonly object s_lock = new object();

        private static readonly Dictionary<string, int> s_counts = new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> s_channelIds = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> s_channelOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        private static string s_mainChannelId;

        private static int s_watchers;

        private static readonly SocialStreamKeeper s_stream =
            new SocialStreamKeeper(s_lock, "SocialChatCapture", null, () => s_watchers > 0,
                                   TimeSpan.FromSeconds(AppConstants.SocialChatCaptureLingerSeconds))
            {
                MayConnect = () => LabsService.ChatEnabled && SocialPermissions.Has(SocialPermissions.ReadChat),
                Attach = stream => stream.ChannelMessageReceived += OnChannelMessage,
                Detach = stream => stream.ChannelMessageReceived -= OnChannelMessage,
                Connected = OnConnected,
                Dropped = ForgetChannels
            };

        public static void Initialize()
        {
            s_stream.FollowAccount();
        }

        public static SocialChatWatch Watch()
        {
            bool start;
            lock (s_lock)
            {
                s_watchers++;
                s_stream.OnDemandChanged();
                start = s_stream.NeedsStart;
            }

            if (start) s_stream.Start();
            return new SocialChatWatch();
        }

        public static void OnSuspending()
        {
            s_stream.Suspend();
        }

        public static void OnResuming()
        {
            s_stream.Resume();
        }

        internal static void Release()
        {
            int idleTicket;
            lock (s_lock)
            {
                if (s_watchers > 0) s_watchers--;
                idleTicket = s_stream.OnDemandChanged();
            }

            s_stream.CloseWhenIdle(idleTicket);
        }

        internal static void Change(string added, string removed)
        {
            SocialStream stream;
            string join = null;
            string leaveChannel = null;

            lock (s_lock)
            {
                stream = s_stream.Live;

                if (added != null)
                {
                    int count;
                    s_counts.TryGetValue(added, out count);
                    s_counts[added] = count + 1;
                    if (count == 0) join = added;
                }

                if (removed != null)
                {
                    int count;
                    if (s_counts.TryGetValue(removed, out count))
                    {
                        if (count <= 1)
                        {
                            s_counts.Remove(removed);
                            string channelId;
                            if (s_channelIds.TryGetValue(removed, out channelId))
                            {
                                s_channelIds.Remove(removed);
                                s_channelOwners.Remove(channelId);
                                leaveChannel = channelId;
                            }
                        }
                        else
                        {
                            s_counts[removed] = count - 1;
                        }
                    }
                }
            }

            if (stream == null) return;

            if (join != null) JoinConversation(stream, join);
            if (leaveChannel != null) Disconnect(stream, leaveChannel);
        }

        internal static void Rejoin(string key)
        {
            SocialStream stream;
            lock (s_lock)
            {
                stream = s_stream.Live;
                if (stream == null || !s_counts.ContainsKey(key)) return;
            }

            JoinConversation(stream, key);
        }

        internal static void MarkRead(string key)
        {
            SocialStream stream;
            string channelId;
            lock (s_lock)
            {
                stream = s_stream.Live;
                if (stream == null || !s_channelIds.TryGetValue(key, out channelId)) return;
            }

            JObject body = new JObject();
            body.Add("id", new JValue(channelId));
            body.Add("type", new JValue("read"));
            body.Add("body", new JObject());
            Send(stream, "ch", body);
        }

        private static void JoinConversation(SocialStream stream, string key)
        {
            string channelId;
            lock (s_lock)
            {
                if (!s_channelIds.TryGetValue(key, out channelId))
                {
                    channelId = Guid.NewGuid().ToString("N");
                    s_channelIds[key] = channelId;
                    s_channelOwners[channelId] = key;
                }
            }

            var isRoom = SocialChatKeys.IsRoom(key);
            JObject parameters = new JObject();
            if (isRoom) parameters.Add("roomId", new JValue(SocialChatKeys.RoomIdOf(key)));
            else parameters.Add("otherId", new JValue(key));

            JObject body = new JObject();
            body.Add("channel", new JValue(isRoom ? ChatRoomChannel : ChatUserChannel));
            body.Add("id", new JValue(channelId));
            body.Add("params", parameters);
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
                AppLog.Error($"SocialChatCapture: could not send {type}", ex);
            }
        }

        private static Action OnConnected(SocialStream stream, bool reconnected)
        {
            string mainId = Guid.NewGuid().ToString("N");
            s_mainChannelId = mainId;
            s_channelIds.Clear();
            s_channelOwners.Clear();
            var others = new List<string>(s_counts.Keys);

            return () =>
            {
                JObject main = new JObject();
                main.Add("channel", new JValue(MainChannel));
                main.Add("id", new JValue(mainId));
                Send(stream, "connect", main);

                foreach (var other in others)
                {
                    JoinConversation(stream, other);
                }

                if (reconnected) SocialChatService.OnLiveReconnected();
            };
        }

        private static void ForgetChannels()
        {
            s_channelIds.Clear();
            s_channelOwners.Clear();
            s_mainChannelId = null;
        }

        private static void OnChannelMessage(object sender, SocialChannelEventArgs e)
        {
            try
            {
                string other;
                bool isMain;
                lock (s_lock)
                {
                    isMain = string.Equals(e.ChannelId, s_mainChannelId, StringComparison.Ordinal);
                    s_channelOwners.TryGetValue(e.ChannelId, out other);
                }

                if (isMain)
                {
                    if (string.Equals(e.Type, "newChatMessage", StringComparison.Ordinal))
                    {
                        SocialChatService.ApplyFromMainChannel(SocialChatMessage.FromJson(e.Body as JObject));
                    }
                    else if (string.Equals(e.Type, "notification", StringComparison.Ordinal))
                    {
                        SocialChatService.OfferNotification(SocialJson.String(e.Body as JObject, "type"));
                    }
                    return;
                }

                if (other == null) return;

                switch (e.Type)
                {
                    case "message":
                        SocialChatService.ApplyIncoming(SocialChatMessage.FromJson(e.Body as JObject));
                        break;
                    case "deleted":
                        if (e.Body != null && e.Body.Type == JTokenType.String) SocialChatService.ApplyDeleted(other, (string)e.Body);
                        break;
                    case "react":
                    case "unreact":
                        var reaction = e.Body as JObject;
                        var reactor = SocialUser.FromJson(SocialJson.Object(reaction, "user"));
                        SocialChatService.ApplyReaction(other,
                                                        SocialJson.String(reaction, "messageId"),
                                                        SocialJson.String(reaction, "reaction"),
                                                        string.Equals(e.Type, "react", StringComparison.Ordinal),
                                                        reactor == null ? null : reactor.Id);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialChatCapture: could not handle a chat event", ex);
            }
        }
    }
}
