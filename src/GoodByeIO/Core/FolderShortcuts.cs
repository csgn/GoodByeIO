using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>
    /// While the system drive is fully closed in Explorer, allowed folders cannot be opened by path. Each one is mapped
    /// to a drive letter and gets a shortcut on the desktop (pure logic).
    /// </summary>
    public static class FolderShortcuts
    {
        static string Trim(string p) { return p.Length > 3 ? p.TrimEnd('\\') : p; }

        public static List<string> Wanted(IEnumerable<string> folders, bool active, string role, char systemDrive, string desktop)
        {
            if (!active || role == "Admin" || folders == null) return new List<string>();
            return folders.Where(f => f != null).Select(Trim)
                .Where(f => f.Length > 3 && char.ToUpperInvariant(f[0]) == char.ToUpperInvariant(systemDrive) && f[1] == ':')
                .Where(f => !string.Equals(f, Trim(desktop), StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <param name="ours">Letters we mapped earlier.</param>
        /// <param name="taken">Letters already in use on the system.</param>
        public static Dictionary<string, char> Assign(IEnumerable<string> wanted, IDictionary<char, string> ours, IEnumerable<char> taken)
        {
            var res = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<char>(taken.Select(char.ToUpperInvariant));
            var list = wanted.ToList();
            foreach (var f in list)
                foreach (var o in ours)
                    if (string.Equals(o.Value, f, StringComparison.OrdinalIgnoreCase) && !res.ContainsValue(o.Key)) { res[f] = o.Key; used.Add(o.Key); break; }
            var next = 'Z';
            foreach (var f in list.Where(f => !res.ContainsKey(f)))
            {
                while (next > 'D' && used.Contains(next)) next--;
                if (next <= 'D') break;
                res[f] = next; used.Add(next);
            }
            return res;
        }

        public static Dictionary<string, string> Names(IEnumerable<string> folders)
        {
            var res = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in folders)
            {
                var name = Path.GetFileName(Trim(f));
                var candidate = name;
                for (int i = 2; !used.Add(candidate); i++) candidate = name + " (" + i + ")";
                res[f] = candidate;
            }
            return res;
        }
    }
}
