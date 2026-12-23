using System;
using System.Collections.Generic;
using System.Linq;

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
            return ids == null ? known : ids.Aggregate(known, (newest, id) => IsNewer(id, newest) ? id : newest);
        }
    }
}
