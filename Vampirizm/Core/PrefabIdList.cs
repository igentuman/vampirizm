using System;
using System.Collections.Generic;

namespace Vampirizm.Core
{
    public static class PrefabIdList
    {
        private static readonly char[] Separators = { ',', ';', '\n', '\r' };

        public static HashSet<string> Parse(string raw) => Parse(raw, new List<string>());

        public static HashSet<string> Parse(string raw, List<string> errors)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(raw)) return ids;
            foreach (string entry in raw.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                string id = entry.Trim();
                if (id.Length == 0) continue;
                if (id.IndexOf(' ') >= 0 || id.IndexOf(':') >= 0 || !ids.Add(id)) errors.Add(id);
            }
            return ids;
        }
    }
}
