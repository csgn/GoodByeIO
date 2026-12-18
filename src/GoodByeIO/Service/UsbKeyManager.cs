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
    /// <summary>USB kurtarma anahtarini hazirlar ve aktifken takildiginda dogrular.</summary>
    public class UsbKeyManager : IUsbKeyService
    {
        readonly ShieldEngine _e; readonly ConfigStore _store; readonly SessionLocks _locks; readonly PnpDeviceControl _pnp; readonly Logger _log;
        volatile bool _busy;
        DateTime _lastAttempt = DateTime.MinValue;
        bool _wasPresent;
        bool _armed = true;

        /// <summary>Yeni hazirlanan anahtar takiliyken tetiklenmesin: once cikarilip yeniden takilmali.</summary>
        public void Disarm() { _armed = false; }
        public bool KeyReady { get; private set; }
        public int KeyOfferId { get; private set; }

        public UsbKeyManager(ShieldEngine e, ConfigStore store, SessionLocks locks, PnpDeviceControl pnp, Logger log)
        {
            _e = e; _store = store; _locks = locks; _pnp = pnp; _log = log;
        }

        public bool Busy { get { return _busy; } }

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
                        catch (Exception ex) { _log.Error("USB drive query failed (" + d["DeviceID"] + "): " + ex.Message); } // diger diskler listelenmeye devam eder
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
                if (File.Exists(paths[1])) File.Delete(paths[1]); // eski konumdaki gecersiz anahtar
                File.WriteAllText(path, UsbKeyFile.Build(out hash, drive.DeviceId));
                File.SetAttributes(path, FileAttributes.Hidden | FileAttributes.ReadOnly);
                deviceId = drive.DeviceId;
                Disarm();
                return true;
            }
            catch (Exception ex) { _log.Error("USB key write failed: " + ex.Message); hash = null; return false; }
        }

        /// <summary>Izleyiciden her turda cagrilir: anahtar USB takili mi diye bakar.</summary>
        public void Tick()
        {
            var cfg = _store.Current;
            if (_busy) return;
            if (cfg.UsbKeyDevice == null || cfg.UsbKeyHash == null || !(cfg.Active || _locks.Any)) { KeyReady = false; return; }
            bool present = _pnp.IsPresent(cfg.UsbKeyDevice);
            if (!present) { _wasPresent = false; _armed = true; KeyReady = false; return; }
            if (!_armed || KeyReady) return;
            if (_wasPresent && (DateTime.UtcNow - _lastAttempt).TotalSeconds < 60) return;
            _wasPresent = true; _lastAttempt = DateTime.UtcNow; _busy = true;
            new Thread(() => { try { TryUnlock(cfg); } finally { _busy = false; } }) { IsBackground = true }.Start();
        }

        void TryUnlock(Config cfg)
        {
            _log.Info("USB unlock key device detected; verifying.");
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
                // Kullanici karar verene kadar hicbir sey degismez: USB engeli geri konur.
                if (lifted && _store.Current.Active) _e.Apply(new[] { Category.UsbStorage });
                if (ok) { KeyOfferId++; KeyReady = true; _log.Info("USB unlock key verified; waiting for the user's choice."); }
                else _log.Warn("USB unlock key invalid or unreadable.");
            }
        }
    }
}
