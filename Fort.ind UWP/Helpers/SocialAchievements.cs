using System;

namespace Fort.ind_UWP
{
    public static class SocialAchievements
    {
        private const string TitlePrefix = "SocialAchievementTitle_";

        private const string DescriptionPrefix = "SocialAchievementDescription_";

        public static string Title(string achievement)
        {
            return Lookup(TitlePrefix, achievement);
        }

        public static string Description(string achievement)
        {
            return Lookup(DescriptionPrefix, achievement);
        }

        private static string Lookup(string prefix, string achievement)
        {
            if (string.IsNullOrWhiteSpace(achievement) || !IsPlainName(achievement)) return null;

            var key = prefix + achievement;
            var value = LocalizedStrings.Get(key);
            return string.IsNullOrEmpty(value) || string.Equals(value, key, StringComparison.Ordinal) ? null : value;
        }

        private static bool IsPlainName(string achievement)
        {
            foreach (var ch in achievement)
            {
                if (!(ch >= 'a' && ch <= 'z') && !(ch >= 'A' && ch <= 'Z') && !(ch >= '0' && ch <= '9')) return false;
            }

            return true;
        }
    }
}
