using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Applies the rules, backs up, restores and re-applies them against tampering.</summary>
    public class ShieldEngine
    {
        public const string BackupPath = @"SOFTWARE\GoodByeIO\Backup";
        public const string DevicesPath = @"SOFTWARE\GoodByeIO\Devices";
        public const string ClassDevicesPath = @"SOFTWARE\GoodByeIO\ClassDevices";

        readonly IRegistry _reg;
        readonly IServices _svc;
        readonly IDeviceControl _dev;
        readonly Logger _log;
        readonly object _lock = new object();

        public ShieldEngine(IRegistry r, IServices s, IDeviceControl d, Logger log)
        {
            _reg = r; _svc = s; _dev = d; _log = log;
        }

        static string Key(RegistryRule r) { return r.Path + "|" + r.Name; }
        static void Step(Action<string> p, string key) { if (p != null) p(key); }
        static IEnumerable<Category> Ordered(IEnumerable<Category> cats)
        {
            var set = new HashSet<Category>(cats);
            return Profile.AllCategories.Where(set.Contains);
        }

        public bool IsActive { get { return _reg.ValueNames(BackupPath).Count > 0; } }

        public IReadOnlyList<string> BlockedDevices { get { return _reg.ValueNames(DevicesPath); } }

        public bool IsCategoryApplied(Category c)
        {
            if (Rules.For(c).Any(r => _reg.GetDword(BackupPath, Key(r)) != null || _reg.GetDword(BackupPath, Key(r) + "|absent") != null)) return true;
            // Devices can be disabled for any group (class block, or a group with exceptions).
                foreach (var id in _reg.ValueNames(ClassDevicesPath))
                    if (string.Equals(_reg.GetString(ClassDevicesPath, id), c.ToString(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public ApplyResult Apply(IEnumerable<Category> cats, Action<string> progress = null)
        {
            lock (_lock)
            {
                var res = new ApplyResult();
                foreach (var cat in Ordered(cats))
                {
                    Step(progress, "apply." + cat);
                    foreach (var rule in Rules.For(cat)) ApplyRule(rule, res);
                    foreach (var s in Rules.Services.Where(x => x.Category == cat && x.StopOnBlock)) StopService(s, res);
                    if (Rules.ClassBlock(cat)) ApplyClassBlock(cat, null, res);
                }
                return res;
            }
        }

        void ApplyRule(RegistryRule rule, ApplyResult res)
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
                if (cur != rule.BlockedValue)
                {
                    _reg.SetDword(rule.Path, rule.Name, rule.BlockedValue);
                    _log.Info(rule.Path + "\\" + rule.Name + ": " + (cur.HasValue ? cur.Value.ToString() : "(none)") + " -> " + rule.BlockedValue);
                }
            }
            catch (Exception ex)
            {
                res.Failed++;
                _log.Error(rule.Path + "\\" + rule.Name + " write failed: " + ex.Message);
            }
        }

        void StopService(ServiceRule s, ApplyResult res)
        {
            try
            {
                if (_svc.Exists(s.ServiceName) && _svc.IsRunning(s.ServiceName))
                {
                    _svc.Stop(s.ServiceName);
                    _log.Info("Service stopped: " + s.ServiceName);
                }
            }
            catch (Exception ex)
            {
                res.Failed++;
                _log.Error("Service stop failed (" + s.ServiceName + "): " + ex.Message);
            }
        }

        public ApplyResult Restore(Action<string> progress = null)
        {
            lock (_lock)
            {
                var res = Restore(Profile.AllCategories, progress);
                Step(progress, "restore.devices");
                RestoreDevices(res);
                return res;
            }
        }

        public ApplyResult Restore(IEnumerable<Category> cats, Action<string> progress = null)
        {
            lock (_lock)
            {
                var res = new ApplyResult();
                foreach (var cat in Ordered(cats))
                {
                    Step(progress, "restore." + cat);
                    foreach (var rule in Rules.For(cat)) RestoreRule(rule, res);
                    foreach (var s in Rules.Services.Where(x => x.Category == cat)) StartService(s, res);
                    RestoreClassBlock(cat, res);
                }
                return res;
            }
        }

        void RestoreRule(RegistryRule rule, ApplyResult res)
        {
            try
            {
                var key = Key(rule);
                var orig = _reg.GetDword(BackupPath, key);
                var absent = _reg.GetDword(BackupPath, key + "|absent") != null;
                if (orig.HasValue)
                {
                    _reg.SetDword(rule.Path, rule.Name, orig.Value);
                    _log.Info(rule.Path + "\\" + rule.Name + " restored: " + orig.Value);
                }
                else if (absent)
                {
                    _reg.Delete(rule.Path, rule.Name);
                    _log.Info(rule.Path + "\\" + rule.Name + " removed (was absent)");
                }
                else if (_reg.GetDword(rule.Path, rule.Name) == rule.BlockedValue)
                {
                    if (rule.DefaultValue.HasValue) _reg.SetDword(rule.Path, rule.Name, rule.DefaultValue.Value);
                    else _reg.Delete(rule.Path, rule.Name);
                    _log.Warn(rule.Path + "\\" + rule.Name + ": no backup, reset to default");
                }
                _reg.Delete(BackupPath, key);
                _reg.Delete(BackupPath, key + "|absent");
            }
            catch (Exception ex)
            {
                res.Failed++;
                _log.Error(rule.Path + "\\" + rule.Name + " restore failed: " + ex.Message);
            }
        }

        void StartService(ServiceRule s, ApplyResult res)
        {
            try
            {
                if (_svc.Exists(s.ServiceName) && !_svc.IsRunning(s.ServiceName))
                {
                    _svc.Start(s.ServiceName);
                    _log.Info("Service started: " + s.ServiceName);
                }
            }
            catch (Exception ex)
            {
                res.Failed++;
                _log.Error("Service start failed (" + s.ServiceName + "): " + ex.Message);
            }
        }

        void RestoreDevices(ApplyResult res)
        {
            foreach (var id in BlockedDevices.ToList()) UnblockDeviceCore(id, res);
        }

        void UnblockDeviceCore(string id, ApplyResult res)
        {
            try
            {
                if (_dev.Enable(id)) _log.Info("Device re-enabled: " + id);
                else _log.Warn("Device could not be re-enabled or is not present: " + id);
                _reg.Delete(DevicesPath, id);
            }
            catch (Exception ex)
            {
                res.Failed++;
                _log.Error("Device re-enable failed (" + id + "): " + ex.Message);
            }
        }

        /// <summary>Treats the profile as the target state: reverts what is extra, applies what is missing.</summary>
        public ApplyResult Sync(Profile p, Action<string> progress = null)
        {
            lock (_lock)
            {
                var res = new ApplyResult();
                var partial = Partial(p);
                var drop = Profile.AllCategories.Where(c => !p.Categories.Contains(c) && IsCategoryApplied(c)).ToList();
                if (drop.Count > 0) res.Failed += Restore(drop, progress).Failed;
                res.Failed += Apply(p.Categories.Where(c => !partial.Contains(c)), progress).Failed;
                foreach (var c in partial)
                {
                    Step(progress, "apply." + c);
                    ApplyExceptions(c, p.AllowedIn(c), res);
                }

                Step(progress, "apply.devices");
                foreach (var id in BlockedDevices.Where(id => !p.Devices.Contains(id)).ToList()) UnblockDeviceCore(id, res);
                var present = SafeList();
                foreach (var id in p.Devices)
                {
                    var d = present.FirstOrDefault(x => string.Equals(x.InstanceId, id, StringComparison.OrdinalIgnoreCase));
                    if (d == null) { _log.Info("Profile device not present (will be blocked when connected): " + id); continue; }
                    if (d.Disabled && BlockedDevices.Contains(id, StringComparer.OrdinalIgnoreCase)) continue;
                    if (!BlockDevice(d.InstanceId)) res.Failed++;
                }
                return res;
            }
        }

        /// <summary>Tamper repair: re-applies everything that does not match the profile. Returns the number of items fixed.</summary>
        public int Enforce(Profile p, bool rules = true)
        {
            lock (_lock)
            {
                int fixes = 0;
                var partial = Partial(p);
                var bad = rules ? Check(p.Categories.Where(c => !partial.Contains(c))).Where(r => !r.Ok).ToList() : new List<CheckRow>();
                if (bad.Count > 0)
                {
                    foreach (var r in bad) _log.Warn("Tamper detected: " + r.Item + " = " + r.Actual + " (expected " + r.Expected + ")");
                    Apply(bad.Select(r => r.Category).Distinct());
                    fixes += bad.Count;
                }
                if (p.Devices.Count > 0 && _dev.IsSupported)
                {
                    foreach (var d in SafeList().Where(x => p.Devices.Contains(x.InstanceId) && !x.Disabled))
                    {
                        _log.Warn("Profile device is enabled, disabling: " + d.Name);
                        if (BlockDevice(d.InstanceId)) fixes++;
                    }
                }
                var classCats = p.Categories.Where(c => Rules.ClassBlock(c) || partial.Contains(c)).ToList();
                if (classCats.Count > 0 && _dev.IsSupported)
                    foreach (var d in SafeList().Where(x => x.Category != null && !x.IsHid && !x.Disabled && classCats.Contains(x.Category.Value)
                        && !p.AllowedIn(x.Category.Value).Contains(x.InstanceId)))
                    {
                        _log.Warn("Class device appeared, disabling (" + d.Category + "): " + d.Name);
                        try { if (_dev.Disable(d.InstanceId)) { _reg.SetString(ClassDevicesPath, d.InstanceId, d.Category.Value.ToString()); fixes++; } } catch (Exception ex) { _log.Error("Class enforce failed: " + ex.Message); }
                    }
                return fixes;
            }
        }

        IReadOnlyList<DeviceInfo> SafeList()
        {
            try { return _dev.List(); } catch (Exception ex) { _log.Error("Device list failed: " + ex.Message); return new DeviceInfo[0]; }
        }

        // Groups with at least one allowed device are enforced device by device instead of by policy.
        // Without per-device control the whole group stays blocked.
        List<Category> Partial(Profile p)
        {
            return _dev.IsSupported ? p.Categories.Where(c => p.AllowedIn(c).Count > 0).ToList() : new List<Category>();
        }

        void ApplyExceptions(Category cat, ICollection<string> allowed, ApplyResult res)
        {
            // Lift the policy/service rules of the group first; they would block the allowed device too.
            foreach (var rule in Rules.For(cat)) RestoreRule(rule, res);
            foreach (var s in Rules.Services.Where(x => x.Category == cat)) StartService(s, res);
            foreach (var id in _reg.ValueNames(ClassDevicesPath).Where(allowed.Contains).ToList())
            {
                _dev.Enable(id);
                _reg.Delete(ClassDevicesPath, id);
            }
            ApplyClassBlock(cat, allowed, res);
        }

        void ApplyClassBlock(Category cat, ICollection<string> allowed, ApplyResult res)
        {
            if (!_dev.IsSupported) { _log.Warn("Class blocking not supported (pnputil): " + cat); return; }
            foreach (var d in SafeList().Where(x => x.Category == cat && !x.IsHid && !x.Disabled && (allowed == null || !allowed.Contains(x.InstanceId))))
            {
                try
                {
                    if (_dev.Disable(d.InstanceId)) { _reg.SetString(ClassDevicesPath, d.InstanceId, cat.ToString()); _log.Info("Class device blocked (" + cat + "): " + d.Name); }
                    else res.Failed++;
                }
                catch (Exception ex) { res.Failed++; _log.Error("Class device disable failed (" + d.InstanceId + "): " + ex.Message); }
            }
        }

        void RestoreClassBlock(Category cat, ApplyResult res)
        {
            foreach (var id in _reg.ValueNames(ClassDevicesPath).ToList())
            {
                if (!string.Equals(_reg.GetString(ClassDevicesPath, id), cat.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (!_dev.Enable(id)) _log.Warn("Class device not re-enabled or absent: " + id); else _log.Info("Class device re-enabled: " + id);
                    _reg.Delete(ClassDevicesPath, id);
                }
                catch (Exception ex) { res.Failed++; _log.Error("Class device enable failed (" + id + "): " + ex.Message); }
            }
        }

        public IReadOnlyList<CheckRow> Check(IEnumerable<Category> cats)
        {
            var rows = new List<CheckRow>();
            foreach (var cat in Ordered(cats))
            {
                foreach (var rule in Rules.For(cat))
                {
                    var cur = _reg.GetDword(rule.Path, rule.Name);
                    rows.Add(new CheckRow
                    {
                        Category = rule.Category,
                        Item = rule.Path + "\\" + rule.Name,
                        Expected = rule.BlockedValue.ToString(),
                        Actual = cur.HasValue ? cur.Value.ToString() : "-",
                        Ok = cur == rule.BlockedValue
                    });
                }
                foreach (var s in Rules.Services.Where(x => x.Category == cat && x.StopOnBlock))
                {
                    var running = _svc.Exists(s.ServiceName) && _svc.IsRunning(s.ServiceName);
                    rows.Add(new CheckRow
                    {
                        Category = s.Category,
                        Item = "Service: " + s.ServiceName,
                        Expected = "stopped",
                        Actual = running ? "running" : "stopped",
                        Ok = !running
                    });
                }
            }
            return rows;
        }

        public bool BlockDevice(string instanceId)
        {
            if (!_dev.IsSupported) { _log.Warn("Per-device blocking is not supported on this Windows version."); return false; }
            var d = SafeList().FirstOrDefault(x => string.Equals(x.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase));
            if (d == null) { _log.Warn("Unknown device: " + instanceId); return false; }
            if (d.IsHid || d.Category == null) { _log.Warn("Protected device cannot be blocked: " + d.Name); return false; }
            if (!_dev.Disable(d.InstanceId)) { _log.Error("Device could not be disabled: " + instanceId); return false; }
            _reg.SetDword(DevicesPath, d.InstanceId, 1);
            _log.Info("Device blocked: " + d.Name + " (" + d.InstanceId + ")");
            return true;
        }

        public bool UnblockDevice(string instanceId)
        {
            var res = new ApplyResult();
            UnblockDeviceCore(instanceId, res);
            return res.Success;
        }
    }
}
