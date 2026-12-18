using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Fort.ind_UWP.Tests
{
    internal static class AppSource
    {
        public static string RequestedPermissions()
        {
            var source = File.ReadAllText(RepoPaths.App(Path.Join("Services", "SocialPermissions.cs")));
            var values = Regex.Matches(source, "const string (\\w+) = \"([^\"]+)\";")
                              .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
            var requested = Regex.Match(source, @"const string Requested =([^;]+);").Groups[1].Value;

            return string.Join(",", Regex.Matches(requested, @"[A-Z]\w+").Select(match => values[match.Value]));
        }
    }
}
