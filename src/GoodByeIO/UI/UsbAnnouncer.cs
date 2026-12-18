using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.UI
{
    /// <summary>Tracks which Master USB should be announced as "plugged in".</summary>
    public class UsbAnnouncer
    {
        readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _own = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // drive letters written in this session

        static string Letter(string path) { return path.Substring(0, 2); }

        /// <summary>We are writing to this drive: not announced until it is removed.</summary>
        public void Created(string drive) { _own.Add(Letter(drive)); }

        /// <param name="configs">Settings files found on the plugged-in drives.</param>
        /// <param name="drives">Roots of the plugged-in drives.</param>
        /// <returns>The file to announce, or null.</returns>
        public string Fresh(IList<string> configs, IList<string> drives)
        {
            _own.IntersectWith(drives.Select(Letter).ToList());
            _seen.RemoveWhere(p => !configs.Contains(p, StringComparer.OrdinalIgnoreCase));
            var fresh = configs.FirstOrDefault(p => !_seen.Contains(p) && !_own.Contains(Letter(p)));
            if (fresh != null) _seen.Add(fresh);
            return fresh;
        }
    }
}
