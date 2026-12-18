using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Builds the list of folders to deny from the allowed folders and hidden disks (pure logic).</summary>
    public static class FolderPlan
    {
        public class Input
        {
            public string UserProfile;                 // C:\Users\ali (or null)
            public string SystemRoot = "C:\\";         // system drive root
            public string[] FixedRoots = new string[0]; // "C:\\", "D:\\"
            public string[] Protected = new string[0];  // never denied (Windows, Program Files...)
            public Func<string, IEnumerable<string>> Children;
        }

        static string Trim(string p) { return p.Length > 3 ? p.TrimEnd('\\') : p; }
        static bool Same(string a, string b) { return string.Equals(Trim(a), Trim(b), StringComparison.OrdinalIgnoreCase); }
        static bool Under(string path, string dir) { return Trim(path).StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }

        /// <summary>
        /// Explorer policy masks (bit 0 = A:). hide: hide in "This PC"; noView: block browsing the drive.
        /// NTFS denies cannot be written on the system drive (programs would stop working), so folder limits close it in Explorer.
        /// </summary>
        public static void DriveMasks(Profile p, char systemDrive, out int hide, out int noView)
        {
            int mask = 0;
            Action<char> add = d => { int bit = char.ToUpperInvariant(d) - 'A'; if (bit >= 0 && bit < 26) mask |= 1 << bit; };
            foreach (var d in p.Drives) add(d[0]);
            if (p.Folders.Count > 0) add(systemDrive);
            hide = noView = mask;
        }

        public static bool MasksChanged(int? oldHide, int? oldNoView, int hide, int noView)
        {
            return (oldHide ?? 0) != hide || (oldNoView ?? 0) != noView;
        }

        public static List<string> Denied(Profile p, Input i)
        {
            var res = new List<string>();
            var hidden = i.FixedRoots.Where(r => !Same(r, i.SystemRoot) && p.Drives.Contains(r.Substring(0, 1))).ToList();
            res.AddRange(hidden);
            if (p.Folders.Count == 0) return res;

            // Folders of allowed programs stay open too (otherwise the program cannot run).
            var allowed = p.Folders.Concat(p.Apps.Where(a => a.LastIndexOf('\\') > 2).Select(a => a.Substring(0, a.LastIndexOf('\\'))))
                .Select(Trim).ToList();
            // Folder shortcuts live on the desktop: the desktop always stays readable.
            if (i.UserProfile != null) allowed.Add(i.UserProfile + "\\Desktop");
            foreach (var root in i.FixedRoots.Where(r => !hidden.Contains(r))) Walk(root, allowed, i, res);
            return res;
        }

        static void Walk(string dir, List<string> allowed, Input i, List<string> res)
        {
            if (allowed.Any(a => Same(a, dir) || Under(dir, a))) return;
            var users = i.SystemRoot.TrimEnd('\\') + "\\Users";
            foreach (var child in i.Children(dir) ?? Enumerable.Empty<string>())
            {
                if (i.Protected.Any(x => Same(x, child))) continue;
                if (allowed.Any(a => Same(a, child))) continue;
                if (Same(child, users))
                {
                    // Other users' profiles are already protected; only the own profile and Public are handled.
                    if (i.UserProfile != null) Walk(i.UserProfile, allowed, i, res);
                    var pub = users + "\\Public";
                    if (!allowed.Any(a => Same(a, pub) || Under(pub, a))) res.Add(pub);
                    continue;
                }
                if (allowed.Any(a => Under(a, child))) { Walk(child, allowed, i, res); continue; }
                res.Add(child);
            }
        }
    }
}
