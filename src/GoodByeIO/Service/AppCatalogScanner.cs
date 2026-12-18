using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    /// <summary>Baslat menusu kisayollarindan secilebilir program listesini cikarir (tum kullanicilar).</summary>
    public class AppCatalogScanner
    {
        readonly Logger _log;
        readonly object _lock = new object();
        List<AppDto> _cache = new List<AppDto>();
        HashSet<string> _paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime _at = DateTime.MinValue;

        public AppCatalogScanner(Logger log) { _log = log; }

        public IReadOnlyList<AppDto> List() { Refresh(); lock (_lock) return _cache; }
        public ICollection<string> Paths() { Refresh(); lock (_lock) return _paths; }

        static IEnumerable<string> Dirs()
        {
            yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            var root = Path.Combine(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), "Users");
            if (!Directory.Exists(root)) yield break;
            foreach (var u in Directory.GetDirectories(root))
                yield return Path.Combine(u, @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs");
        }

        static IEnumerable<string> Links(string dir)
        {
            var found = new List<string>();
            try
            {
                if (!Directory.Exists(dir)) return found;
                found.AddRange(Directory.GetFiles(dir, "*.lnk"));
                foreach (var d in Directory.GetDirectories(dir)) found.AddRange(Links(d));
            }
            catch { }
            return found;
        }

        void Refresh()
        {
            lock (_lock)
            {
                if ((DateTime.UtcNow - _at).TotalSeconds < 60) return;
                _at = DateTime.UtcNow;
                try
                {
                    var type = Type.GetTypeFromProgID("WScript.Shell");
                    var shell = Activator.CreateInstance(type);
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var lnk in Dirs().SelectMany(Links))
                    {
                        try
                        {
                            var sc = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                            var target = sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string;
                            if (string.IsNullOrEmpty(target) || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                            if (Path.GetFileName(target).StartsWith("unins", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!map.ContainsKey(target)) map[target] = Path.GetFileNameWithoutExtension(lnk);
                        }
                        catch { }
                    }
                    _cache = map.Select(x => new AppDto { Path = x.Key, Name = x.Value }).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                    _paths = new HashSet<string>(map.Keys, StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception ex) { _log.Error("Program list failed: " + ex.Message); }
            }
        }
    }
}
