using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using GoodByeIO.Core;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>Kayit defteri degisikliklerini aninda yakalar (+3 sn yoklama) ve korumayi yeniden uygular.</summary>
    public class TamperWatcher
    {
        static readonly string[] Keys =
        {
            @"SYSTEM\CurrentControlSet\Services\USBSTOR", @"SYSTEM\CurrentControlSet\Services\UASPStor",
            @"SYSTEM\CurrentControlSet\Services\cdrom", @"SYSTEM\CurrentControlSet\Services\Spooler",
            @"SOFTWARE\Policies\Microsoft\Windows", @"SOFTWARE\GoodByeIO"
        };

        readonly ShieldEngine _e; readonly ConfigStore _store; readonly Logger _log; readonly Func<bool> _paused; readonly Action _tick; readonly Action<string> _violation;
        readonly ManualResetEvent _stopEv = new ManualResetEvent(false);
        Thread _t;

        public TamperWatcher(ShieldEngine e, ConfigStore store, Logger log, Func<bool> paused, Action extraTick, Action<string> onViolation = null)
        {
            _e = e; _store = store; _log = log; _paused = paused; _tick = extraTick; _violation = onViolation;
        }

        public void Start() { _t = new Thread(Run) { IsBackground = true, Name = "tamper" }; _t.Start(); }
        public void Stop() { _stopEv.Set(); }

        void Run()
        {
            var keys = new List<RegistryKey>(); var events = new List<AutoResetEvent>();
            try
            {
                var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                foreach (var path in Keys)
                {
                    RegistryKey k = null;
                    try { k = hklm.OpenSubKey(path, RegistryKeyPermissionCheck.Default, System.Security.AccessControl.RegistryRights.Notify | System.Security.AccessControl.RegistryRights.ReadKey); } catch { }
                    if (k == null) continue;
                    var ev = new AutoResetEvent(false);
                    keys.Add(k); events.Add(ev);
                    Arm(k, ev, path.StartsWith("SOFTWARE"));
                }
                var waits = events.Cast<WaitHandle>().Concat(new WaitHandle[] { _stopEv }).ToArray();
                while (true)
                {
                    int i = WaitHandle.WaitAny(waits, 3000);
                    if (i == waits.Length - 1) break;
                    if (i != WaitHandle.WaitTimeout && i < keys.Count)
                        Arm(keys[i], events[i], Keys.Length > i && keys[i].Name.IndexOf("SOFTWARE", StringComparison.OrdinalIgnoreCase) >= 0);
                    Tick();
                }
            }
            catch (Exception ex) { _log.Error("Tamper watcher stopped: " + ex.Message); }
            finally { foreach (var k in keys) k.Dispose(); }
        }

        void Arm(RegistryKey k, AutoResetEvent ev, bool subtree)
        {
            Win32.RegNotifyChangeKeyValue(k.Handle.DangerousGetHandle(), subtree,
                Win32.REG_NOTIFY_CHANGE_NAME | Win32.REG_NOTIFY_CHANGE_LAST_SET, ev.SafeWaitHandle.DangerousGetHandle(), true);
        }

        void Tick()
        {
            try
            {
                if (_paused()) return;
                var cfg = _store.Current;
                if (cfg.Tamper && _store.RepairIfTampered()) { _log.Warn("Tamper detected: GoodByeIO settings were changed externally and have been restored."); if (_violation != null) _violation("tamper"); }
                if (cfg.Active)
                {
                    int n = _e.Enforce(cfg.Profile, cfg.Tamper);
                    if (n > 0) { _log.Warn("Tamper protection restored " + n + " item(s)."); if (_violation != null) _violation("device"); }
                }
                if (_tick != null) _tick();
            }
            catch (Exception ex) { _log.Error("Tamper tick failed: " + ex.Message); }
        }
    }
}
