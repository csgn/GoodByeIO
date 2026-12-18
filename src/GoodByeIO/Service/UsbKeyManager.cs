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
    /// USB anahtarini hazirlar, takildiginda dogrular (karari kullanici verir), kisitli kullaniciya bellegi kapatir
    /// ve duraklatma sirasinda cikarildigini bildirir.
    /// </summary>
    public class UsbKeyManager : IUsbKeyService
    {
        const string GuardPath = @"SOFTWARE\GoodByeIO\KeyGuard"; // kapattigimiz aygit: servis kapansa da geri acilabilsin
        readonly ShieldEngine _e; readonly ConfigStore _store; readonly SessionLocks _locks; readonly PnpDeviceControl _pnp; readonly Logger _log; readonly IRegistry _reg;
        readonly object _guardLock = new object();
        volatile bool _busy;
        DateTime _lastAttempt = DateTime.MinValue, _absentSince = DateTime.MinValue;
        bool _wasPresent;
        bool _armed = true;

        public bool KeyReady { get; private set; }
        public int KeyOfferId { get; private set; }
        /// <summary>Duraklatma sirasinda anahtar cikarildi.</summary>
        public Action Removed;
        /// <summary>O an bilgisayari kullanan kisi kisitli mi (kimse yoksa: evet).</summary>
        public Func<bool> RestrictedUser = () => false;

        public UsbKeyManager(ShieldEngine e, ConfigStore store, SessionLocks locks, PnpDeviceControl pnp, Logger log, IRegistry reg)
        {
            _e = e; _store = store; _locks = locks; _pnp = pnp; _log = log; _reg = reg;
        }

        public bool Busy { get { return _busy; } }

        /// <summary>Yeni hazirlanan anahtar takiliyken sorulmasin: once cikarilip yeniden takilmali.</summary>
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

        // ---------------- bellegi kapatma / acma ----------------

        void Close(string deviceId)
        {
            lock (_guardLock)
            {
                if (_reg.GetString(GuardPath, "Device") != null) return;
                _reg.SetString(GuardPath, "Device", deviceId); // once kaydet
                if (_pnp.Disable(deviceId)) _log.Info("Key drive closed for the restricted user.");
                else { _reg.Delete(GuardPath, "Device"); _log.Warn("Key drive could not be closed."); }
            }
        }

        /// <summary>Kapattigimiz bellegi geri acar (yonetici geldi, koruma kalkti, servis duruyor).</summary>
        public void Open()
        {
            lock (_guardLock)
            {
                var id = _reg.GetString(GuardPath, "Device");
                if (id == null) return;
                // Takili degilse kayit kalir: yeniden takildiginda acilir.
                if (_pnp.IsPresent(id) && _pnp.Enable(id)) { _reg.Delete(GuardPath, "Device"); _log.Info("Key drive opened again."); }
            }
        }

        // ---------------- izleme ----------------

        /// <summary>Izleyiciden her turda cagrilir.</summary>
        public void Tick()
        {
            if (_busy) return;
            var cfg = _store.Current;
            if (cfg.UsbKeyDevice == null || cfg.UsbKeyHash == null) { KeyReady = false; Open(); return; }

            bool present = _pnp.IsPresent(cfg.UsbKeyDevice);
            if (!present)
            {
                _wasPresent = false; _armed = true; KeyReady = false;
                if (!cfg.PausedByKey) { _absentSince = DateTime.MinValue; return; }
                // Kisa sureli kayboluslara (aygitin yeniden baslamasi) karsi birkac saniye beklenir.
                if (_absentSince == DateTime.MinValue) { _absentSince = DateTime.UtcNow; return; }
                if ((DateTime.UtcNow - _absentSince).TotalSeconds < 4) return;
                _absentSince = DateTime.MinValue;
                var removed = Removed; if (removed != null) removed();
                return;
            }
            _absentSince = DateTime.MinValue;

            bool guarded = cfg.Active || _locks.Any;
            bool ask = guarded && _armed && !KeyReady && !(_wasPresent && (DateTime.UtcNow - _lastAttempt).TotalSeconds < 60);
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
            Open(); // onceki takista kapatilmis olabilir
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
                // Kullanici karar verene kadar hicbir sey degismez: USB engeli geri konur, bellek kisitliya kapatilir.
                Guard(_store.Current);
                if (lifted && _store.Current.Active) _e.Apply(new[] { Category.UsbStorage });
                if (ok) { KeyOfferId++; KeyReady = true; _log.Info("USB unlock key verified; waiting for the user's choice."); }
                else _log.Warn("USB unlock key invalid or unreadable.");
            }
        }
    }
}
