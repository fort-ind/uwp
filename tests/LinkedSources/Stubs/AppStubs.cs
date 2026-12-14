using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Fort.ind_UWP
{
    public static class AppLog
    {
        private static readonly List<string> s_entries = new List<string>();

        public static IReadOnlyList<string> Entries
        {
            get { lock (s_entries) return s_entries.ToArray(); }
        }

        public static void Clear()
        {
            lock (s_entries) s_entries.Clear();
        }

        public static void Error(string message, Exception ex)
        {
            Record("ERROR " + message + " - " + Describe(ex));
        }

        public static void Warning(string message)
        {
            Record("WARN " + message);
        }

        public static void Crash(string message, Exception ex)
        {
            Record("CRASH " + message + " - " + Describe(ex));
        }

        public static string Describe(Exception ex)
        {
            return ex == null ? "(no exception)" : ex.GetType().FullName + ": " + ex.Message;
        }

        public static Task<string> ReadDiagnosticsAsync()
        {
            return Task.FromResult(string.Join(Environment.NewLine, Entries));
        }

        public static void Flush()
        {
        }

        private static void Record(string line)
        {
            lock (s_entries) s_entries.Add(line);
        }
    }

    public static class MisskeyAuthService
    {
        public const string InstanceHost = "social.fort1nd.com";
    }

    public static class ProfileService
    {
        public static UserProfile CurrentUser { get; set; }
    }
}
