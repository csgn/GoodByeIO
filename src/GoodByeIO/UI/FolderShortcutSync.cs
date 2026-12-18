using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using Microsoft.Win32;

namespace GoodByeIO.UI
{
    /// <summary>Maps the allowed folders to drive letters in the user's own session and keeps the desktop shortcuts.</summary>
    static class FolderShortcutSync
    {
        const string StateKey = @"Software\GoodByeIO\FolderDrives"; // name: letter, data: folder|shortcut
        const int Remove = 2, ExactMatch = 4;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DefineDosDevice(int flags, string device, string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int QueryDosDevice(string device, StringBuilder target, int max);

        public static void Apply(StatusDto st)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var folders = st.Profile == null || st.Profile.Folders == null ? new string[0]
                : st.Profile.Folders.Select(f => PathTokens.Expand(f, home)).Where(f => f != null && Directory.Exists(f)).ToArray();
            var wanted = FolderShortcuts.Wanted(folders, st.Active, st.Role,
                Environment.GetFolderPath(Environment.SpecialFolder.Windows)[0], desktop);

            using (var k = Registry.CurrentUser.CreateSubKey(StateKey))
            {
                var ours = new Dictionary<char, string>();
                var links = new Dictionary<char, string>();
                foreach (var name in k.GetValueNames())
                {
                    var parts = ((k.GetValue(name) as string) ?? "").Split('|');
                    if (name.Length != 1 || parts.Length != 2) continue;
                    ours[name[0]] = parts[0]; links[name[0]] = parts[1];
                }
                var taken = Environment.GetLogicalDrives().Select(d => d[0]).Where(c => !(ours.ContainsKey(c) && Target(c) == ours[c])).ToList();
                var map = FolderShortcuts.Assign(wanted, ours, taken);
                var names = FolderShortcuts.Names(map.Keys);

                foreach (var o in ours.Where(o => !map.Any(m => m.Value == o.Key && string.Equals(m.Key, o.Value, StringComparison.OrdinalIgnoreCase))).ToList())
                {
                    if (File.Exists(links[o.Key])) File.Delete(links[o.Key]);
                    if (Target(o.Key) == o.Value) DefineDosDevice(Remove | ExactMatch, o.Key + ":", o.Value);
                    k.DeleteValue(o.Key.ToString(), false);
                }
                foreach (var m in map)
                {
                    var drive = m.Value + ":";
                    if (Target(m.Value) != m.Key && !DefineDosDevice(0, drive, m.Key)) continue;
                    var link = Path.Combine(desktop, names[m.Key] + ".lnk");
                    string old;
                    links.TryGetValue(m.Value, out old);
                    // A file of the same name that is not ours is neither overwritten nor deleted later.
                    if (File.Exists(link) && !links.Values.Contains(link)) link = Path.Combine(desktop, names[m.Key] + " (GoodByeIO).lnk");
                    if (old != null && old != link && File.Exists(old)) File.Delete(old);
                    k.SetValue(m.Value.ToString(), m.Key + "|" + link);
                    if (!File.Exists(link)) Create(link, drive + "\\");
                }
            }
        }

        static string Target(char letter)
        {
            var sb = new StringBuilder(1024);
            if (QueryDosDevice(letter + ":", sb, sb.Capacity) == 0) return null;
            var t = sb.ToString();
            return t.StartsWith(@"\??\") ? t.Substring(4) : null;
        }

        static void Create(string link, string target)
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            var shell = Activator.CreateInstance(type);
            var sc = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            var t = sc.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "GoodByeIO folder shortcut" });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }
    }
}
