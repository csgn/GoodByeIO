using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using GoodByeIO.Core;
using GoodByeIO.UI;

namespace GoodByeIO
{
    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

        [STAThread]
        static int Main(string[] args)
        {
            var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ShieldApp", "shield.log");
            var log = new Logger(logPath);
            bool cli = args.Length > 0;
            if (cli) AttachConsole(-1);

            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                const string msg = "Shield yönetici olarak çalıştırılmalıdır.";
                if (cli) Console.WriteLine(msg); else MessageBox.Show(msg, "Shield", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }

            var reg = new WindowsRegistry();
            var dev = new PnpDeviceControl(log);
            var engine = new ShieldEngine(reg, new WindowsServices(), dev, log);
            var gate = new PasswordGate(reg, log, () => DateTime.Now);

            if (cli) return CliRunner.Run(args, engine, gate, log, Console.In, Console.Out);

            bool created;
            using (var mutex = new Mutex(true, @"Global\ShieldApp", out created))
            {
                var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\ShieldAppShow");
                if (!created) { signal.Set(); return 0; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp(engine, dev, gate, log, signal));
            }
            return 0;
        }
    }
}
