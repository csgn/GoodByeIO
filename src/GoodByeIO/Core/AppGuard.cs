using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Decides whether a process in a restricted session must be closed (pure logic).</summary>
    public static class AppGuard
    {
        // System processes that must never be closed, even if they have a Start menu shortcut.
        static readonly HashSet<string> SystemHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe", "rundll32.exe", "dllhost.exe", "conhost.exe", "msiexec.exe", "control.exe", "ctfmon.exe", "sihost.exe", "taskhostw.exe"
        };

        // Closed while screenshots are blocked (a Store app on Windows 11; policy cannot turn it off).
        static readonly HashSet<string> CaptureTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SnippingTool.exe", "ScreenSketch.exe", "ScreenClippingHost.exe", "GameBar.exe", "psr.exe"
        };

        public class Env
        {
            public string WindowsDir;
            public string[] ProgramDirs; // Program Files, Program Files (x86), ProgramData
            public string Self;
        }

        static bool Under(string path, string dir)
        {
            return !string.IsNullOrEmpty(dir) && path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string NameOf(string path) { return path.Substring(path.LastIndexOf('\\') + 1); }
        static string DirOf(string path) { int i = path.LastIndexOf('\\'); return i < 0 ? "" : path.Substring(0, i); }

        /// <param name="catalog">Programs in the Start menu (the ones that can be picked).</param>
        public static bool ShouldKill(string exe, Profile p, ICollection<string> catalog, Env env)
        {
            if (string.IsNullOrEmpty(exe) || p == null) return false;
            if (string.Equals(exe, env.Self, StringComparison.OrdinalIgnoreCase)) return false;
            if (p.Apps.Contains(exe)) return false;
            var name = NameOf(exe);
            var tool = SystemTools.Of(name);
            if (tool != null)
            {
                if (SystemTools.Allowed(tool, p.AllowedTools)) return false;
                if (!p.AllowShell) return true;
            }
            if (p.Categories.Contains(Category.Screenshot) && CaptureTools.Contains(name)) return true;
            if (p.Apps.Count == 0) return false;

            bool listed = catalog.Contains(exe);
            if (Under(exe, env.WindowsDir)) return listed && !SystemHosts.Contains(name);
            if (listed) return true;

            // Helper processes of an allowed program (only in install folders, not in places like the Desktop).
            bool installed = env.ProgramDirs.Any(d => Under(exe, d));
            if (p.Apps.Any(a => (env.ProgramDirs.Any(d => Under(a, d)) || a.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0) && Under(exe, DirOf(a)))) return false;
            if (installed) return false; // background helpers (drivers, antivirus and so on)
            if (exe.IndexOf(@"\AppData\Local\Microsoft\OneDrive\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true; // an exe running from the user folder, USB or another disk
        }
    }
}
