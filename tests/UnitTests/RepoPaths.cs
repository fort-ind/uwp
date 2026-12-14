using System;
using System.IO;

namespace Fort.ind_UWP.Tests
{
    internal static class RepoPaths
    {
        private static readonly Lazy<string> s_root = new Lazy<string>(FindRoot);

        public static string Root
        {
            get { return s_root.Value; }
        }

        public static string App(string relativePath)
        {
            return Path.Join(Root, "Fort.ind UWP", relativePath);
        }

        private static string FindRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Join(directory.FullName, "Fort.ind UWP.sln"))) return directory.FullName;
                directory = directory.Parent;
            }

            throw new InvalidOperationException("Could not find the repository root above " + AppContext.BaseDirectory);
        }
    }
}
