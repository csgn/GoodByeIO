using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;

namespace GoodByeIO.Core
{
    public class PnpDeviceControl : IDeviceControl
    {
        readonly Logger _log;
        bool? _supported;

        public PnpDeviceControl(Logger log) { _log = log; }

        public bool IsSupported
        {
            get
            {
                if (_supported == null)
                {
                    try { string o; Run("/?", out o); _supported = o.IndexOf("disable-device", StringComparison.OrdinalIgnoreCase) >= 0; }
                    catch (Exception ex) { _log.Warn("pnputil check failed: " + ex.Message); _supported = false; }
                }
                return _supported.Value;
            }
        }

        public IReadOnlyList<DeviceInfo> List()
        {
            var res = new List<DeviceInfo>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, PNPClass, PNPDeviceID, ConfigManagerErrorCode, Present FROM Win32_PnPEntity"))
                    foreach (ManagementObject o in s.Get())
                    {
                        var present = o["Present"];
                        if (present is bool && !(bool)present) continue;
                        var id = o["PNPDeviceID"] as string; var cls = o["PNPClass"] as string;
                        bool hid; var cat = DeviceClassifier.Classify(cls, id, out hid);
                        if (cat == null && !hid) continue;
                        var code = o["ConfigManagerErrorCode"];
                        res.Add(new DeviceInfo { InstanceId = id, Name = (o["Name"] as string) ?? id, Category = cat, IsHid = hid, Disabled = code != null && Convert.ToInt32(code) == 22 });
                    }
            }
            catch (Exception ex) { _log.Error("Device list failed (WMI): " + ex.Message); }
            return res;
        }

        public bool Restart(string id) { return Pnp("/restart-device", id); }

        public bool IsPresent(string id)
        {
            try
            {
                var q = "SELECT DeviceID FROM Win32_PnPEntity WHERE DeviceID='" + id.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
                using (var s = new ManagementObjectSearcher(q))
                using (var r = s.Get()) return r.Count > 0;
            }
            catch { return false; }
        }

        public bool Disable(string id) { return Pnp("/disable-device", id); }
        public bool Enable(string id) { return Pnp("/enable-device", id); }

        bool Pnp(string verb, string id)
        {
            try
            {
                string o; int code = Run(verb + " \"" + id + "\"", out o);
                _log.Info("pnputil " + verb + " " + id + " -> " + code + " " + o.Trim().Replace("\r\n", " "));
                return code == 0 || code == 3010;
            }
            catch (Exception ex) { _log.Error("pnputil failed: " + ex.Message); return false; }
        }

        static int Run(string args, out string output)
        {
            var psi = new ProcessStartInfo("pnputil.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(30000);
                return p.ExitCode;
            }
        }
    }
}
