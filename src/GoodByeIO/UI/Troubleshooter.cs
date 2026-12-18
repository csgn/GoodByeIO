using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GoodByeIO.Ipc;
using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    public enum Level { Problem, Warning, Ok }

    public class Finding
    {
        public Level Level;
        public string Key;          // string key
        public int Count;           // {0} in the text
        public bool CanStartService;
    }

    /// <summary>State collected for troubleshooting (can be collected while the service is down).</summary>
    public class Facts
    {
        public bool Installed, ServiceRunning, Reachable, Active, KeyRegistered;
        public string Role, ServiceVersion, AppVersion;
        public string[] Log = new string[0];
        public string[] Sessions = new string[0];
    }

    public static class Troubleshooter
    {
        static string[] Errors(Facts f) { return f.Log.Where(l => l.Contains("[ERROR]")).ToArray(); }

        /// <summary>Findings, problems first.</summary>
        public static List<Finding> Evaluate(Facts f)
        {
            var res = new List<Finding>();
            Action<Level, string> add = (level, key) => res.Add(new Finding { Level = level, Key = key });

            if (!f.Installed) add(Level.Problem, "check.notinstalled");
            else if (!f.ServiceRunning) res.Add(new Finding { Level = Level.Problem, Key = "check.service.stopped", CanStartService = true });
            else if (!f.Reachable) add(Level.Problem, "check.service.silent");
            else add(Level.Ok, "check.service.ok");

            if (f.Reachable)
            {
                if (f.Active) add(Level.Ok, "check.protection.on"); else add(Level.Warning, "check.protection.off");
                if (f.ServiceVersion != f.AppVersion) add(Level.Warning, "check.version.mismatch"); else add(Level.Ok, "check.version.ok");
                add(Level.Ok, f.Role == "Admin" ? "check.role.admin" : "check.role.restricted");
                add(Level.Ok, f.KeyRegistered ? "check.key.on" : "check.key.off");
            }

            var errors = Errors(f).Length;
            if (errors > 0) res.Add(new Finding { Level = Level.Warning, Key = "check.errors", Count = errors });
            return res.OrderBy(x => (int)x.Level).ToList();
        }

        /// <summary>Plain text to copy for support (English).</summary>
        public static string Report(Facts f)
        {
            var sb = new StringBuilder();
            sb.AppendLine("GoodByeIO troubleshooting report");
            sb.AppendLine("Windows: " + Environment.OSVersion.VersionString);
            sb.AppendLine("App version: " + f.AppVersion + "   Service version: " + (f.ServiceVersion ?? "-"));
            sb.AppendLine("Installed: " + f.Installed + "   Service running: " + f.ServiceRunning + "   Reachable: " + f.Reachable);
            sb.AppendLine("Protection active: " + f.Active + "   Role: " + (f.Role ?? "-") + "   Key registered: " + f.KeyRegistered);
            sb.AppendLine("Findings: " + string.Join(", ", Evaluate(f).Select(x => x.Level + " " + x.Key)));
            sb.AppendLine("Sessions:");
            foreach (var line in f.Sessions) sb.AppendLine("  " + line);
            sb.AppendLine("Log (last " + f.Log.Length + " lines):");
            foreach (var line in f.Log) sb.AppendLine(line);
            return sb.ToString();
        }

        // ---------------- collecting state ----------------

        static string[] Tail(string path, int lines)
        {
            try
            {
                using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s))
                {
                    var last = new Queue<string>();
                    string line;
                    while ((line = r.ReadLine()) != null) { last.Enqueue(line); if (last.Count > lines) last.Dequeue(); }
                    return last.ToArray();
                }
            }
            catch (Exception ex) { return new[] { "(log not readable: " + ex.Message + ")" }; }
        }

        static string[] SessionLines()
        {
            var r = Svc.Call(new Request { Cmd = Cmd.Sessions }, 3000);
            return r.Ok && r.Log != null ? r.Log.Select(x => x.Message).ToArray() : new string[0];
        }

        public static Facts Collect()
        {
            var st = Svc.Status();
            var running = Installer.IsRunning();
            return new Facts
            {
                Installed = Installer.IsInstalled(), ServiceRunning = running || st != null, Reachable = st != null,
                Active = st != null && st.Active, KeyRegistered = st != null && st.UsbKeyConfigured,
                Role = st == null ? null : st.Role, ServiceVersion = st == null ? null : st.Version,
                AppVersion = Updater.CurrentVersion, Log = Tail(GoodByeService.LogPath, 60), Sessions = SessionLines()
            };
        }
    }
}
