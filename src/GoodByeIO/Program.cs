using System;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using GoodByeIO.Service;
using GoodByeIO.UI;

namespace GoodByeIO
{
    static class Program
    {
        static Mutex _instance;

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
                    try { return Installer.Install(); } catch { return 1; }
                case "--uninstall":
                    try { return Installer.Uninstall(); } catch { return 1; }
                case "--apply-update":
                    try { return Updater.ApplyUpdate(args.Length > 1 ? args[1] : Installer.InstallDir); } catch { return 1; }
            }

            Strings.Init();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            _instance = new Mutex(true, @"Local\GoodByeIO.Tray", out created);
            var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GoodByeIO.Show");
            if (!created) { show.Set(); return 0; }
            Application.Run(new TrayApp(show, mode != "--tray"));
            return 0;
        }

        public static void ReleaseInstance()
        {
            try { if (_instance != null) { _instance.ReleaseMutex(); _instance.Dispose(); _instance = null; } } catch { }
        }
    }
}
