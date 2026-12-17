using System;
using System.Linq;
using System.ServiceProcess;

namespace GoodByeIO.Core
{
    public class WindowsServices : IServices
    {
        static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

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
                s.Start(); s.WaitForStatus(ServiceControllerStatus.Running, Wait);
            }
        }
    }
}
