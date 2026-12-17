using System.Diagnostics;
using System.Windows.Forms;

namespace Shield.Core
{
    public static class StartupTask
    {
        const string Name = "ShieldApp";

        static int Schtasks(string args)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(15000); return p.ExitCode; }
        }

        public static bool IsEnabled() { return Schtasks("/Query /TN " + Name) == 0; }
        public static bool Enable() { return Schtasks("/Create /TN " + Name + " /TR \"\\\"" + Application.ExecutablePath + "\\\"\" /SC ONLOGON /RL HIGHEST /F") == 0; }
        public static bool Disable() { return Schtasks("/Delete /TN " + Name + " /F") == 0; }
    }
}
