using System;
using System.Collections.Generic;

namespace Fort.ind_UWP
{
    public static class SocialIds
    {
        public static bool IsNewer(string id, string than)
        {
            return !string.IsNullOrEmpty(id) && (string.IsNullOrEmpty(than) || string.CompareOrdinal(id, than) > 0);
        }

        public static string Newest(string known, IEnumerable<string> ids)
        {
            var newest = known;
            if (ids == null) return newest;

            foreach (var id in ids)
            {
                if (IsNewer(id, newest)) newest = id;
            }

            return newest;
        }
    }
}
