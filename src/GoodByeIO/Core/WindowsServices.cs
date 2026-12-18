using System;
using System.Diagnostics;
using System.Linq;
using System.ServiceProcess;

namespace GoodByeIO.Core
{
    public class WindowsServices : IServices
    {
        static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

        public static string ScStartType(int? start)
        {
            return start == 2 ? "auto" : start == 3 ? "demand" : start == 4 ? "disabled" : null;
        }

        static void Sync(string name)
        {
            var type = ScStartType(new WindowsRegistry().GetDword(@"SYSTEM\CurrentControlSet\Services\" + name, "Start"));
            if (type == null) return; // driver or boot service: leave it alone
            var psi = new ProcessStartInfo("sc.exe", "config " + name + " start= " + type) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(10000); }
        }

        public bool Exists(string name)
        {
            return ServiceController.GetServices().Any(s => string.Equals(s.ServiceName, name, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsRunning(string name)
        {
            using (var s = new ServiceController(name)) return s.Status == ServiceControllerStatus.Running;
        }

        public void Stop(string name)
        {
            using (var s = new ServiceController(name))
            {
                if (s.Status == ServiceControllerStatus.Stopped) return;
                s.Stop(); s.WaitForStatus(ServiceControllerStatus.Stopped, Wait);
            }
        }

        public void Start(string name)
        {
            using (var s = new ServiceController(name))
            {
                if (s.Status == ServiceControllerStatus.Running) return;
                // The start type is written straight to the registry, so the Service Control Manager may still think it is
                // "disabled"; unless it is notified, dependencies included, it cannot be started until a reboot.
                foreach (var d in s.ServicesDependedOn) using (d) Sync(d.ServiceName);
                Sync(name);
                s.Start(); s.WaitForStatus(ServiceControllerStatus.Running, Wait);
            }
        }
    }
}
