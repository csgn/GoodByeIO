using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32;

namespace GoodByeIO.Service
{
    /// <summary>Install (Program Files + Windows service) and uninstall. Runs with administrator rights.</summary>
    public static class Installer
    {
        public static string InstallDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GoodByeIO"); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, "GoodByeIO.exe"); } }

        public static bool IsInstalled()
        {
            try { return ServiceController.GetServices().Any(s => s.ServiceName == ServiceSecurity.ServiceName); } catch { return false; }
        }

        public static bool IsRunning()
        {
            try { using (var s = new ServiceController(ServiceSecurity.ServiceName)) return s.Status == ServiceControllerStatus.Running; } catch { return false; }
        }

        static int Sc(string args)
        {
            var psi = new ProcessStartInfo("sc.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(30000); return p.ExitCode; }
        }

        public static int Install()
        {
            var self = Process.GetCurrentProcess().MainModule.FileName;
            Directory.CreateDirectory(InstallDir);
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase))
            {
                StopTraysInOtherSessions();
                ReplaceFile(self, InstalledExe);
                var cfg = self + ".config";
                if (File.Exists(cfg)) ReplaceFile(cfg, InstalledExe + ".config");
            }
            if (!IsInstalled())
            {
                int rc = Sc("create " + ServiceSecurity.ServiceName + " binPath= \"\\\"" + InstalledExe + "\\\" --service\" start= auto DisplayName= \"GoodByeIO Protection Service\"");
                if (rc != 0) return rc;
            }
            Sc("description " + ServiceSecurity.ServiceName + " \"Blocks USB storage, CD/DVD, phones and printers to prevent data leaks.\"");
            Sc("failure " + ServiceSecurity.ServiceName + " reset= 10 actions= restart/2000/restart/2000/restart/2000");
            Sc("failureflag " + ServiceSecurity.ServiceName + " 1");
            Sc("start " + ServiceSecurity.ServiceName);
            for (int i = 0; i < 20 && !IsRunning(); i++) Thread.Sleep(500);
            return IsRunning() ? 0 : 2;
        }

        /// <summary>Puts a new file in place even if the old one is still in use: a running exe can only be renamed.</summary>
        public static void ReplaceFile(string source, string target)
        {
            if (File.Exists(target))
            {
                var old = target + ".old-" + Guid.NewGuid().ToString("N");
                File.Move(target, old);
                File.Copy(source, target);
                try { File.Delete(old); } catch (Exception) { } // still running: removed with the folder later
            }
            else File.Copy(source, target);
        }

        // A tray left running in another signed-in account keeps the installed exe locked. The one in this session
        // is waiting for us and closes by itself.
        static void StopTraysInOtherSessions()
        {
            int own;
            using (var self = Process.GetCurrentProcess()) own = self.SessionId;
            foreach (var p in Process.GetProcessesByName("GoodByeIO"))
                using (p)
                {
                    try
                    {
                        if (p.SessionId == 0 || p.SessionId == own || !Core.TrayInstance.IsInstalledCopy(Native.Win32.ProcessPath(p.Id), InstallDir)) continue;
                        p.Kill();
                        p.WaitForExit(5000);
                    }
                    catch (Exception) { } // exited meanwhile
                }
        }

        public static void StopAndWait()
        {
            Sc("stop " + ServiceSecurity.ServiceName);
            for (int i = 0; i < 40 && IsRunning(); i++) Thread.Sleep(500);
        }

        /// <summary>0: running; otherwise the sc.exe error code (or 2: started but not running).</summary>
        public static int StartService()
        {
            int rc = Sc("start " + ServiceSecurity.ServiceName);
            for (int i = 0; i < 20 && !IsRunning(); i++) Thread.Sleep(500);
            return IsRunning() ? 0 : rc != 0 ? rc : 2;
        }

        public static int Uninstall()
        {
            Sc("stop " + ServiceSecurity.ServiceName);
            for (int i = 0; i < 40 && IsRunning(); i++) Thread.Sleep(500);
            if (IsRunning()) return 3; // the service did not agree (protection is on)
            int rc = Sc("delete " + ServiceSecurity.ServiceName);
            StopTraysInOtherSessions();
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    b.DeleteSubKeyTree(@"SOFTWARE\GoodByeIO", false);
            }
            catch { }
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 4 > nul & rmdir /s /q \"" + InstallDir + "\"") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }
            return rc;
        }

        /// <summary>Runs itself as administrator (UAC) and waits for it to finish.</summary>
        public static int RunElevated(string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, args) { Verb = "runas", UseShellExecute = true });
                p.WaitForExit();
                return p.ExitCode;
            }
            catch (Win32Exception) { return -1; } // the user cancelled UAC
        }
    }
}
