using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP
{
    public sealed class SocialNoteWatch : IDisposable
    {
        private readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);

        private bool _disposed;

        internal SocialNoteWatch()
        {
        }

        public void Set(IEnumerable<string> ids)
        {
            if (_disposed) return;

            var next = new HashSet<string>(StringComparer.Ordinal);
            if (ids != null) next.UnionWith(ids.Where(id => !string.IsNullOrEmpty(id)));

            var added = next.Where(id => !_ids.Contains(id)).ToList();
            var removed = _ids.Where(id => !next.Contains(id)).ToList();

            if (added.Count == 0 && removed.Count == 0) return;

            _ids.Clear();
            _ids.UnionWith(next);
            SocialNoteCapture.Change(added, removed);
        }

        public void Dispose()
        {
            if (_disposed) return;

            Set(null);
            _disposed = true;
        }
    }

    public static class SocialNoteCapture
    {
        private static readonly object s_lock = new object();

        private static readonly Dictionary<string, int> s_counts = new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly SocialStreamKeeper s_stream =
            new SocialStreamKeeper(s_lock, "SocialNoteCapture", null, () => s_counts.Count > 0,
                                   TimeSpan.FromSeconds(AppConstants.SocialNoteCaptureLingerSeconds))
            {
                Attach = stream => stream.NoteUpdated += OnNoteUpdated,
                Detach = stream => stream.NoteUpdated -= OnNoteUpdated,
                Connected = OnConnected
            };

        public static void Initialize()
        {
            s_stream.FollowAccount();
        }

        public static SocialNoteWatch Watch()
        {
            return new SocialNoteWatch();
        }

        public static void OnSuspending()
        {
            s_stream.Suspend();
        }

        public static void OnResuming()
        {
            s_stream.Resume();
        }

        internal static void Change(IReadOnlyList<string> added, IReadOnlyList<string> removed)
        {
            var subscribe = new List<string>();
            var unsubscribe = new List<string>();
            SocialStream stream;
            bool start;
            int idleTicket;

            lock (s_lock)
            {
                foreach (var id in added)
                {
                    int count;
                    s_counts.TryGetValue(id, out count);
                    s_counts[id] = count + 1;
                    if (count == 0) subscribe.Add(id);
                }

                foreach (var id in removed)
                {
                    int count;
                    if (!s_counts.TryGetValue(id, out count)) continue;

                    if (count <= 1)
                    {
                        s_counts.Remove(id);
                        unsubscribe.Add(id);
                    }
                    else
                    {
                        s_counts[id] = count - 1;
                    }
                }

                stream = s_stream.Live;
                start = s_stream.NeedsStart;
                idleTicket = s_stream.OnDemandChanged();
            }

            if (stream != null)
            {
                Send(stream, "subNote", subscribe);
                Send(stream, "unsubNote", unsubscribe);
            }

            if (start) s_stream.Start();
            s_stream.CloseWhenIdle(idleTicket);
        }

        private static Action OnConnected(SocialStream stream, bool reconnected)
        {
            var ids = new List<string>(s_counts.Keys);
            return () => Send(stream, "subNote", ids);
        }

        private static async void Send(SocialStream stream, string type, IReadOnlyList<string> ids)
        {
            try
            {
                foreach (var id in ids)
                {
                    JObject body = new JObject();
                    body.Add("id", new JValue(id));
                    if (!await stream.SendAsync(type, body)) return;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error($"SocialNoteCapture: could not send {type}", ex);
            }
        }

        private static void OnNoteUpdated(object sender, SocialNoteStreamEventArgs e)
        {
            try
            {
                if (string.Equals(e.Type, "updated", StringComparison.Ordinal))
                {
                    RefreshNote(e.NoteId);
                    return;
                }

                SocialNoteService.Raise(SocialNoteChange.FromStream(e.NoteId, e.Type, e.Body));
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteCapture: could not handle a note update", ex);
            }
        }

        private static async void RefreshNote(string noteId)
        {
            try
            {
                var result = await SocialContentService.FetchNoteAsync(noteId, CancellationToken.None);
                if (result.Status == SocialApiStatus.Ok)
                {
                    SocialNoteService.Raise(SocialNoteChange.Snapshot(result.Value));
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("SocialNoteCapture: could not refresh an edited note", ex);
            }
        }
    }
}
