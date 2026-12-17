using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    public class ShieldEngine
    {
        public const string BackupPath = @"SOFTWARE\GoodByeIO\Backup";
        public const string DevicesPath = @"SOFTWARE\GoodByeIO\Devices";

        readonly IRegistry _reg;
        readonly IServices _svc;
        readonly IDeviceControl _dev;
        readonly Logger _log;

        public ShieldEngine(IRegistry r, IServices s, IDeviceControl d, Logger log)
        {
            _reg = r; _svc = s; _dev = d; _log = log;
        }

        static string Key(RegistryRule r) { return r.Path + "|" + r.Name; }

        public bool IsActive { get { return _reg.ValueNames(BackupPath).Count > 0; } }

        public IReadOnlyList<string> BlockedDevices { get { return _reg.ValueNames(DevicesPath); } }

        public ApplyResult Apply(IEnumerable<Category> cats)
        {
            var set = new HashSet<Category>(cats);
            var res = new ApplyResult();
            foreach (var rule in Rules.Registry.Where(r => set.Contains(r.Category)))
            {
                try
                {
                    var key = Key(rule);
                    var cur = _reg.GetDword(rule.Path, rule.Name);
                    bool hasBackup = _reg.GetDword(BackupPath, key) != null || _reg.GetDword(BackupPath, key + "|absent") != null;
                    if (!hasBackup)
                    {
                        if (cur.HasValue) _reg.SetDword(BackupPath, key, cur.Value);
                        else _reg.SetDword(BackupPath, key + "|absent", 1);
                    }
                    _reg.SetDword(rule.Path, rule.Name, rule.BlockedValue);
                    _log.Info(rule.Path + "\\" + rule.Name + ": " + (cur.HasValue ? cur.Value.ToString() : "(yok)") + " -> " + rule.BlockedValue);
                }
                catch (Exception ex)
                {
                    res.Failed++;
                    _log.Error(rule.Path + "\\" + rule.Name + " yazılamadı: " + ex.Message);
                }
            }
            foreach (var s in Rules.Services.Where(x => set.Contains(x.Category) && x.StopOnBlock))
            {
                try
                {
                    if (_svc.Exists(s.ServiceName) && _svc.IsRunning(s.ServiceName))
                    {
                        _svc.Stop(s.ServiceName);
                        _log.Info("Servis durduruldu: " + s.ServiceName);
                    }
                }
                catch (Exception ex)
                {
                    res.Failed++;
                    _log.Error("Servis durdurulamadı (" + s.ServiceName + "): " + ex.Message);
                }
            }
            return res;
        }

        public ApplyResult Restore()
        {
            var res = Restore(Enum.GetValues(typeof(Category)).Cast<Category>());
            RestoreDevices(res);
            return res;
        }

        public ApplyResult Restore(IEnumerable<Category> cats)
        {
            var set = new HashSet<Category>(cats);
            var res = new ApplyResult();
            foreach (var rule in Rules.Registry.Where(r => set.Contains(r.Category)))
            {
                try
                {
                    var key = Key(rule);
                    var orig = _reg.GetDword(BackupPath, key);
                    var absent = _reg.GetDword(BackupPath, key + "|absent") != null;
                    if (orig.HasValue)
                    {
                        _reg.SetDword(rule.Path, rule.Name, orig.Value);
                        _log.Info(rule.Path + "\\" + rule.Name + " geri yüklendi: " + orig.Value);
                    }
                    else if (absent)
                    {
                        _reg.Delete(rule.Path, rule.Name);
                        _log.Info(rule.Path + "\\" + rule.Name + " silindi (orijinalde yoktu)");
                    }
                    else if (_reg.GetDword(rule.Path, rule.Name) == rule.BlockedValue)
                    {
                        if (rule.DefaultValue.HasValue) _reg.SetDword(rule.Path, rule.Name, rule.DefaultValue.Value);
                        else _reg.Delete(rule.Path, rule.Name);
                        _log.Warn(rule.Path + "\\" + rule.Name + ": yedek yoktu, varsayılana döndürüldü");
                    }
                    _reg.Delete(BackupPath, key);
                    _reg.Delete(BackupPath, key + "|absent");
                }
                catch (Exception ex)
                {
                    res.Failed++;
                    _log.Error(rule.Path + "\\" + rule.Name + " geri yüklenemedi: " + ex.Message);
                }
            }
            foreach (var s in Rules.Services.Where(x => set.Contains(x.Category)))
            {
                try
                {
                    if (_svc.Exists(s.ServiceName) && !_svc.IsRunning(s.ServiceName))
                    {
                        _svc.Start(s.ServiceName);
                        _log.Info("Servis başlatıldı: " + s.ServiceName);
                    }
                }
                catch (Exception ex)
                {
                    res.Failed++;
                    _log.Error("Servis başlatılamadı (" + s.ServiceName + "): " + ex.Message);
                }
            }
            return res;
        }

        void RestoreDevices(ApplyResult res)
        {
            foreach (var id in BlockedDevices.ToList())
            {
                try
                {
                    if (!_dev.Enable(id)) _log.Warn("Cihaz etkinleştirilemedi veya takılı değil: " + id);
                    else _log.Info("Cihaz geri etkinleştirildi: " + id);
                    _reg.Delete(DevicesPath, id);
                }
                catch (Exception ex)
                {
                    res.Failed++;
                    _log.Error("Cihaz geri açılamadı (" + id + "): " + ex.Message);
                }
            }
        }

        public IReadOnlyList<CheckRow> Check(IEnumerable<Category> cats)
        {
            var set = new HashSet<Category>(cats);
            var rows = new List<CheckRow>();
            foreach (var rule in Rules.Registry.Where(r => set.Contains(r.Category)))
            {
                var cur = _reg.GetDword(rule.Path, rule.Name);
                rows.Add(new CheckRow
                {
                    Category = rule.Category,
                    Item = rule.Path + "\\" + rule.Name,
                    Expected = rule.BlockedValue.ToString(),
                    Actual = cur.HasValue ? cur.Value.ToString() : "(yok)",
                    Ok = cur == rule.BlockedValue
                });
            }
            foreach (var s in Rules.Services.Where(x => set.Contains(x.Category) && x.StopOnBlock))
            {
                var running = _svc.Exists(s.ServiceName) && _svc.IsRunning(s.ServiceName);
                rows.Add(new CheckRow
                {
                    Category = s.Category,
                    Item = "Servis: " + s.ServiceName,
                    Expected = "durdurulmuş",
                    Actual = running ? "çalışıyor" : "durdurulmuş",
                    Ok = !running
                });
            }
            return rows;
        }

        public bool BlockDevice(string instanceId)
        {
            if (!_dev.IsSupported) { _log.Warn("Tek tek cihaz engelleme bu Windows sürümünde desteklenmiyor."); return false; }
            var d = _dev.List().FirstOrDefault(x => x.InstanceId == instanceId);
            if (d == null) { _log.Warn("Bilinmeyen cihaz: " + instanceId); return false; }
            if (d.IsHid || d.Category == null) { _log.Warn("Korunan cihaz engellenemez: " + d.Name); return false; }
            if (!_dev.Disable(instanceId)) { _log.Error("Cihaz devre dışı bırakılamadı: " + instanceId); return false; }
            _reg.SetDword(DevicesPath, instanceId, 1);
            _log.Info("Cihaz engellendi: " + d.Name + " (" + instanceId + ")");
            return true;
        }

        public bool UnblockDevice(string instanceId)
        {
            var ok = _dev.Enable(instanceId);
            _reg.Delete(DevicesPath, instanceId);
            if (ok) _log.Info("Cihaz açıldı: " + instanceId); else _log.Warn("Cihaz açılamadı: " + instanceId);
            return ok;
        }
    }
}
