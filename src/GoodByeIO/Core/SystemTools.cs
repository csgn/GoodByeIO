using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>The command line and system tools, grouped as they are shown and allowed.</summary>
    public static class SystemTools
    {
        public const string Cmd = "cmd", PowerShell = "powershell", Registry = "registry", TaskManager = "taskmgr", Scripts = "scripts";
        /// <summary>Terminal window that hosts cmd or PowerShell.</summary>
        const string Terminal = "terminal";

        public static readonly string[] All = { Cmd, PowerShell, Registry, TaskManager, Scripts };

        static readonly Dictionary<string, string> Exes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "cmd.exe", Cmd },
            { "powershell.exe", PowerShell }, { "powershell_ise.exe", PowerShell }, { "pwsh.exe", PowerShell },
            { "wt.exe", Terminal }, { "windowsterminal.exe", Terminal },
            { "regedit.exe", Registry }, { "reg.exe", Registry },
            { "taskmgr.exe", TaskManager },
            { "wscript.exe", Scripts }, { "cscript.exe", Scripts }, { "mshta.exe", Scripts }, { "mmc.exe", Scripts },
            { "wsl.exe", Scripts }, { "bash.exe", Scripts }
        };

        /// <summary>The tool group of an executable name, or null if it is not a system tool.</summary>
        public static string Of(string exeName) { string t; return Exes.TryGetValue(exeName, out t) ? t : null; }

        public static bool Allowed(string tool, ICollection<string> allowed)
        {
            return tool == Terminal ? allowed.Contains(Cmd) || allowed.Contains(PowerShell) : allowed.Contains(tool);
        }
    }
}
