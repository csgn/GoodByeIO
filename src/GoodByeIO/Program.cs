using System;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.Service;
using GoodByeIO.UI;

namespace GoodByeIO
{
    static class Program
    {
        static TrayInstance _instance;

        [STAThread]
        static int Main(string[] args)
        {
            var mode = (args.FirstOrDefault() ?? "").ToLowerInvariant();
            switch (mode)
            {
                case "--service":
                    ServiceBase.Run(new GoodByeService());
                    return 0;
                case "--install":
                    if (!Agreement.Accepted(args)) return 2; // refuse to install unless the agreement was accepted
                    try { return Installer.Install(); }
                    catch (Exception ex) { new Logger(GoodByeService.LogPath).Error("Install failed: " + ex.Message); return 1; }
                case "--start-service":
                    try { return Installer.StartService(); } catch { return 1; }
                case "--uninstall":
                    try { return Installer.Uninstall(); } catch { return 1; }
                case "--apply-update":
                    try { return Updater.ApplyUpdate(args.Length > 1 ? args[1] : Installer.InstallDir); } catch { return 1; }
            }

            Strings.Init();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (mode == "--setup" && args.Length > 1) return Setup(args[1]);
            if (mode == "--import" && args.Length > 1) { Application.Run(new ImportForm(args[1])); return 0; }
            var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GoodByeIO.Show");
            _instance = TrayInstance.Acquire(@"Local\GoodByeIO.Tray", Updater.CurrentVersion,
                TrayInstance.IsInstalledCopy(Application.ExecutablePath, Installer.InstallDir), StopStaleTrays);
            if (_instance == null) { if (mode != "--tray") show.Set(); return 0; }
            Application.Run(new TrayApp(show, mode != "--tray"));
            return 0;
        }

        // Master USB install.bat: install (UAC), load the configuration as the signed-in user, start the tray.
        static int Setup(string config)
        {
            if (!Installer.IsInstalled() && !AgreementView.Ask()) return 1;
            if (!Installer.IsInstalled() && (Installer.RunElevated(Agreement.InstallArguments) != 0 || !Installer.IsInstalled()))
            {
                MessageBox.Show(Strings.T("setup.install.failed"), "GoodByeIO");
                return 1;
            }
            Application.Run(new ImportForm(config));
            try { System.Diagnostics.Process.Start(Installer.InstalledExe, "--tray"); } catch { }
            return 0;
        }

        // Close copies left over from an older version (including the standby copies of 4.7.3 and earlier).
        static void StopStaleTrays()
        {
            int session;
            using (var self = System.Diagnostics.Process.GetCurrentProcess()) session = self.SessionId;
            foreach (var id in TrayInstance.Running(session, Installer.InstallDir))
                try { using (var p = System.Diagnostics.Process.GetProcessById(id)) { p.Kill(); p.WaitForExit(3000); } }
                catch { }
        }

        public static void ReleaseInstance()
        {
            if (_instance != null) { _instance.Dispose(); _instance = null; }
        }
    }
}
