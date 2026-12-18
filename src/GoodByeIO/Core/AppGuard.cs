using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Kisitli oturumdaki bir surecin kapatilip kapatilmayacagina karar verir (saf mantik).</summary>
    public static class AppGuard
    {
        static readonly HashSet<string> ShellTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "cmd.exe", "powershell.exe", "powershell_ise.exe", "pwsh.exe", "wt.exe", "windowsterminal.exe",
            "regedit.exe", "reg.exe", "mmc.exe", "taskmgr.exe", "wscript.exe", "cscript.exe", "mshta.exe",
            "wsl.exe", "bash.exe"
        };

        // Baslat menusunde kisayolu olsa bile kapatilmamasi gereken sistem surecleri.
        static readonly HashSet<string> SystemHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe", "rundll32.exe", "dllhost.exe", "conhost.exe", "msiexec.exe", "control.exe", "ctfmon.exe", "sihost.exe", "taskhostw.exe"
        };

        // Ekran goruntusu engelliyken kapatilanlar (Windows 11'de Store uygulamasi; ilke ile kapatilamiyor).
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

        /// <param name="catalog">Baslat menusundeki programlar (secilebilir olanlar).</param>
        public static bool ShouldKill(string exe, Profile p, ICollection<string> catalog, Env env)
        {
            if (string.IsNullOrEmpty(exe) || p == null) return false;
            if (string.Equals(exe, env.Self, StringComparison.OrdinalIgnoreCase)) return false;
            if (p.Apps.Contains(exe)) return false;
            var name = NameOf(exe);
            if (!p.AllowShell && ShellTools.Contains(name)) return true;
            if (p.Categories.Contains(Category.Screenshot) && CaptureTools.Contains(name)) return true;
            if (p.Apps.Count == 0) return false;

            bool listed = catalog.Contains(exe);
            if (Under(exe, env.WindowsDir)) return listed && !SystemHosts.Contains(name);
            if (listed) return true;

            // Izinli programin yardimci surecleri (yalnizca kurulum klasorlerinde; Masaustu gibi yerlerde degil).
            bool installed = env.ProgramDirs.Any(d => Under(exe, d));
            if (p.Apps.Any(a => (env.ProgramDirs.Any(d => Under(a, d)) || a.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0) && Under(exe, DirOf(a)))) return false;
            if (installed) return false; // arka plan yardimcilari (surucu, antivirus vb.)
            if (exe.IndexOf(@"\AppData\Local\Microsoft\OneDrive\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true; // kullanici klasoru, USB veya baska diskten calisan exe
        }
    }
}
