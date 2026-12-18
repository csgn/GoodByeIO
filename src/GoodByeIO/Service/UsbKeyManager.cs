using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Threading;
using GoodByeIO.Core;
using GoodByeIO.Ipc;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Prepares the USB key, verifies it on insertion (the user decides), closes the drive to restricted users
    /// and reports when it is removed during a pause.
    /// </summary>
    public class UsbKeyManager : IUsbKeyService
    {
        const string GuardPath = @"SOFTWARE\GoodByeIO\KeyGuard"; // the device we closed: can be reopened even if the service stops
        readonly ShieldEngine _e; readonly ConfigStore _store; readonly SessionLocks _locks; readonly PnpDeviceControl _pnp; readonly Logger _log; readonly IRegistry _reg;
        readonly object _guardLock = new object();
        volatile bool _busy;
        DateTime _lastAttempt = DateTime.MinValue, _absentSince = DateTime.MinValue;
        bool _wasPresent, _offered; // the question was created for this insertion
        bool _armed = true;

        public bool KeyReady { get; private set; }
        public int KeyOfferId { get; private set; }
        /// <summary>The key was removed during a pause.</summary>
        public Action Removed;
        /// <summary>Is the person at the computer right now restricted (nobody: yes).</summary>
        public Func<bool> RestrictedUser = () => false;

        public UsbKeyManager(ShieldEngine e, ConfigStore store, SessionLocks locks, PnpDeviceControl pnp, Logger log, IRegistry reg)
        {
            _e = e; _store = store; _locks = locks; _pnp = pnp; _log = log; _reg = reg;
        }

        public bool Busy { get { return _busy; } }

        /// <summary>Do not ask while a freshly prepared key is still plugged in: it has to be removed and inserted again.</summary>
        public void Disarm() { _armed = false; }

        public IReadOnlyList<DriveDto> ListDrives()
        {
            var res = new List<DriveDto>();
            try
            {
                using (var disks = new ManagementObjectSearcher("SELECT DeviceID, PNPDeviceID, InterfaceType, Size FROM Win32_DiskDrive"))
                    foreach (ManagementObject d in disks.Get())
                    {
                        var pnpId = d["PNPDeviceID"] as string;
                        var up = Win32.ParentDeviceId(pnpId);
                        if (!UsbDisk.IsUsb(d["InterfaceType"] as string, pnpId, up)) continue;
                        var parent = up ?? pnpId;
                        var size = d["Size"] == null ? "" : (Convert.ToDouble(d["Size"]) / 1e9).ToString("0.#") + " GB";
                        try
                        {
                            foreach (var ld in DriveQuery.LogicalDisks((string)d["DeviceID"]))
                                res.Add(new DriveDto { Letter = ld.Key, Label = ld.Value, DeviceId = parent, Size = size });
                        }
                        catch (Exception ex) { _log.Error("USB drive query failed (" + d["DeviceID"] + "): " + ex.Message); } // the other disks are still listed
                    }
            }
            catch (Exception ex) { _log.Error("USB drive list failed: " + ex.Message); }
            return res;
        }

        public bool Prepare(string letter, out string deviceId, out string hash)
        {
            deviceId = null; hash = null;
            var drive = System.Linq.Enumerable.FirstOrDefault(ListDrives(), x => string.Equals(x.Letter, letter, StringComparison.OrdinalIgnoreCase));
            if (drive == null || string.IsNullOrEmpty(drive.DeviceId)) { _log.Warn("USB drive not found: " + letter); return false; }
            try
            {
                var paths = UsbKeyFile.Paths(drive.Letter + "\\");
                var path = paths[0];
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                foreach (var old in paths) if (File.Exists(old)) File.SetAttributes(old, FileAttributes.Normal);
                if (File.Exists(paths[1])) File.Delete(paths[1]); // invalid key in the old location
                File.WriteAllText(path, UsbKeyFile.Build(out hash, drive.DeviceId));
                File.SetAttributes(path, FileAttributes.Hidden | FileAttributes.ReadOnly);
                deviceId = drive.DeviceId;
                Disarm();
                return true;
            }
            catch (Exception ex) { _log.Error("USB key write failed: " + ex.Message); hash = null; return false; }
        }

        // ---------------- closing / opening the drive ----------------

        void Close(string deviceId)
        {
            lock (_guardLock)
            {
                if (_reg.GetString(GuardPath, "Device") != null) return;
                _reg.SetString(GuardPath, "Device", deviceId); // record first
                if (_pnp.Disable(deviceId)) _log.Info("Key drive closed for the restricted user.");
                else { _reg.Delete(GuardPath, "Device"); _log.Warn("Key drive could not be closed."); }
            }
        }

        /// <summary>Reopens the drive we closed (an administrator arrived, protection was lifted, the service is stopping).</summary>
        public void Open()
        {
            lock (_guardLock)
            {
                var id = _reg.GetString(GuardPath, "Device");
                if (id == null) return;
                // If it is not plugged in the record stays: it is opened when inserted again.
                if (_pnp.IsPresent(id) && _pnp.Enable(id)) { _reg.Delete(GuardPath, "Device"); _log.Info("Key drive opened again."); }
            }
        }

        public void Reconnect()
        {
            var id = _store.Current.UsbKeyDevice;
            if (id == null) return;
            _busy = true; // so a restarting device is not taken for "removed"
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Guard(_store.Current); // stays closed to the restricted user
                    if (_reg.GetString(GuardPath, "Device") == null) _pnp.Restart(id);
                }
                catch (Exception ex) { _log.Warn("Key drive reconnect failed: " + ex.Message); }
                finally { _busy = false; }
            });
        }

        // ---------------- monitoring ----------------

        /// <summary>Called by the watcher on every tick.</summary>
        public void Tick()
        {
            if (_busy) return;
            var cfg = _store.Current;
            if (cfg.UsbKeyDevice == null || cfg.UsbKeyHash == null) { KeyReady = false; Open(); return; }

            bool present = _pnp.IsPresent(cfg.UsbKeyDevice);
            if (!present)
            {
                // Brief disappearances such as a device restart do not count as removal; otherwise the same insertion is asked again.
                if (_absentSince == DateTime.MinValue) _absentSince = DateTime.UtcNow;
                if ((DateTime.UtcNow - _absentSince).TotalSeconds < 4) return;
                _wasPresent = false; _armed = true; _offered = false; KeyReady = false;
                if (!cfg.PausedByKey) return;
                var removed = Removed; if (removed != null) removed();
                return;
            }
            _absentSince = DateTime.MinValue;

            bool guarded = cfg.Active || _locks.Any;
            bool ask = guarded && _armed && !_offered && !(_wasPresent && (DateTime.UtcNow - _lastAttempt).TotalSeconds < 60);
            if (ask)
            {
                _wasPresent = true; _lastAttempt = DateTime.UtcNow; _busy = true;
                new Thread(() => { try { Verify(cfg); } finally { _busy = false; } }) { IsBackground = true }.Start();
                return;
            }
            if (!guarded && !cfg.PausedByKey) KeyReady = false;
            Guard(cfg);
        }

        void Guard(Config cfg)
        {
            if (KeyPolicy.ShouldClose(RestrictedUser(), cfg.Active, cfg.PausedByKey, _locks.Any)) Close(cfg.UsbKeyDevice);
            else Open();
        }

        void Verify(Config cfg)
        {
            _log.Info("USB unlock key device detected; verifying.");
            Open(); // may have been closed on the previous insertion
            bool lifted = _e.IsCategoryApplied(Category.UsbStorage);
            bool ok = false;
            try
            {
                if (lifted) _e.Restore(new[] { Category.UsbStorage });
                _pnp.Restart(cfg.UsbKeyDevice);
                for (int i = 0; i < 25 && !ok; i++)
                {
                    Thread.Sleep(1000);
                    foreach (var d in ListDrives())
                    {
                        if (!string.Equals(d.DeviceId, cfg.UsbKeyDevice, StringComparison.OrdinalIgnoreCase)) continue;
                        foreach (var path in UsbKeyFile.Paths(d.Letter + "\\"))
                        {
                            try
                            {
                                if (File.Exists(path) && new FileInfo(path).Length < 4096 && UsbKeyFile.Verify(File.ReadAllText(path), cfg.UsbKeyHash, cfg.UsbKeyDevice)) { ok = true; break; }
                            }
                            catch (Exception ex) { _log.Warn("USB key read failed: " + ex.Message); }
                        }
                        if (ok) break;
                    }
                }
            }
            finally
            {
                // Nothing changes until the user decides: the USB block is put back, the drive is closed to restricted users.
                Guard(_store.Current);
                if (lifted && _store.Current.Active) _e.Apply(new[] { Category.UsbStorage });
                if (ok) { KeyOfferId++; KeyReady = true; _offered = true; _log.Info("USB unlock key verified; waiting for the user's choice."); }
                else _log.Warn("USB unlock key invalid or unreadable.");
            }
        }
    }
}
