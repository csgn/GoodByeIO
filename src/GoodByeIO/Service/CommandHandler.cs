using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    /// <summary>Servisin is kurallari: kimlik dogrulama, belirtecler, profil, aktif/pasif, kurtarma.</summary>
    public class CommandHandler
    {
        static readonly TimeSpan TokenLife = TimeSpan.FromMinutes(15);
        static readonly HashSet<string> TokenCommands = new HashSet<string> { Cmd.Devices, Cmd.Checks, Cmd.Log, Cmd.ClearLog,
            Cmd.Activate, Cmd.Apply, Cmd.Settings, Cmd.Drives, Cmd.PrepareKey, Cmd.RemoveKey, Cmd.RemoveMaster,
            Cmd.Users, Cmd.CreateUser, Cmd.DeleteUser, Cmd.SetRole, Cmd.Update, Cmd.GetProfile, Cmd.Apps, Cmd.CreateMaster };

        readonly ShieldEngine _e; readonly PasswordGate _g; readonly ConfigStore _store; readonly IDeviceControl _dev;
        readonly Logger _log; readonly SessionLocks _locks; readonly IUsbKeyService _usb; readonly Func<DateTime> _clock;
        readonly RoleStore _roles; readonly Func<int, string> _sid; readonly IUserManager _users; readonly ViolationFeed _feed; readonly ProfileStore _profiles; readonly Func<string> _activeSid;
        readonly Dictionary<string, Tuple<int, DateTime>> _tokens = new Dictionary<string, Tuple<int, DateTime>>();
        readonly object _lock = new object();

        public event Action UninstallApproved;
        public event Action UsbUnlocked;
        public event Action StopRequested;
        public event Action<string> UpdateRequested;
        /// <summary>Profil, rol veya koruma durumu degisti: program/klasor kisitlamalari yeniden hesaplanmali.</summary>
        public event Action RestrictionsChanged;
        public Func<IReadOnlyList<AppDto>> AppCatalog = () => new AppDto[0];
        public MasterUsb Master;
        /// <summary>Acik oturumlara ne uygulandigi (sorun giderme).</summary>
        public Func<IEnumerable<string>> Explain = () => new string[0];
        int _resumeId;
        public string Version = Updater.CurrentVersion;

        public CommandHandler(ShieldEngine e, PasswordGate g, ConfigStore store, IDeviceControl dev, Logger log,
            SessionLocks locks, IUsbKeyService usb, RoleStore roles, Func<int, string> sessionSid, IUserManager users, ViolationFeed feed, ProfileStore profiles, Func<string> activeSid, Func<DateTime> clock)
        {
            _e = e; _g = g; _store = store; _dev = dev; _log = log; _locks = locks; _usb = usb; _roles = roles; _sid = sessionSid; _users = users; _feed = feed; _profiles = profiles; _activeSid = activeSid; _clock = clock;
        }

        Profile ActiveProfile() { return _profiles.Effective(_activeSid(), _roles); }
        void Reconcile() { var h = RestrictionsChanged; if (h != null) h(); }
        bool IsAdmin(int session) { return !_roles.IsConfigured || RoleOf(session) == Role.Admin; }

        // Yazma/yonetim komutlari: yalnizca Admin.
        static readonly HashSet<string> AdminCommands = new HashSet<string> {
            Cmd.Activate, Cmd.Deactivate, Cmd.Apply, Cmd.Settings, Cmd.ClearLog, Cmd.PrepareKey, Cmd.RemoveKey,
            Cmd.Uninstall, Cmd.ChangePassword, Cmd.RegenRecovery, Cmd.Recover,
            Cmd.Users, Cmd.CreateUser, Cmd.DeleteUser, Cmd.SetRole, Cmd.Update, Cmd.GetProfile, Cmd.Apps, Cmd.CreateMaster, Cmd.RemoveMaster };

        Role RoleOf(int session) { return _roles.GetRole(_sid(session)); }

        public Response Handle(Request r, int session, Action<Response> progress)
        {
            if (r == null || r.Cmd == null) return Response.Fail(Err.Unknown);
            Action<string> step = k => { if (progress != null) progress(Response.Step(k)); };
            lock (_lock)
            {
                try { return Dispatch(r, session, step); }
                catch (Exception ex) { _log.Error("Command '" + r.Cmd + "' failed: " + ex.Message); return Response.Fail(Err.Internal); }
            }
        }

        Response Dispatch(Request r, int session, Action<string> step)
        {
            switch (r.Cmd)
            {
                case Cmd.Status: return new Response { Ok = true, Status = Status(session) };
                case Cmd.Setup:
                    if (_g.IsSet) return Response.Fail(Err.Already);
                    if (!IsAdmin(session)) return Response.Fail(Err.Forbidden);
                    if (string.IsNullOrEmpty(r.NewPassword)) return Response.Fail(Err.Empty);
                    _g.Set(r.NewPassword);
                    _roles.SetRole(_sid(session), Role.Admin); // kuran = admin
                    return new Response { Ok = true, RecoveryKey = _g.CreateRecoveryKey(), Token = NewToken(session) };
                case Cmd.Auth:
                {
                    if (RoleOf(session) == Role.Blocked) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    return new Response { Ok = true, Token = NewToken(session) };
                }
                case Cmd.UseKey:
                    // Parola istenmez: takili ve dogrulanmis anahtarin kendisi yetkidir.
                    if (!_usb.KeyReady) return Response.Fail(Err.Usb);
                    if (r.Source == "reset") { OnUsbKeyVerified(); return Response.Success(); }
                    if (r.Source != "pause" && r.Source != "stop") return Response.Fail(Err.Unknown);
                    bool pause = r.Source == "pause" && (_store.Current.Active || _store.Current.PausedByKey);
                    _store.Mutate(c => { c.Active = false; c.PausedByKey = pause; });
                    _e.Restore();
                    Reconcile();
                    _locks.UnlockAll();
                    _log.Warn(pause ? "Protection paused while the USB key stays plugged in." : "Protection turned off with the USB key.");
                    return Response.Success();
                case Cmd.Sessions:
                    if (!IsAdmin(session)) return Response.Fail(Err.Forbidden);
                    return new Response { Ok = true, Log = Explain().Select(l => new LogDto { Message = l }).ToArray() };
                case Cmd.Verify:
                {
                    var err = CheckPassword(r.Password); return err != null ? Response.Fail(err) : Response.Success();
                }
                case Cmd.Unlock:
                {
                    if (RoleOf(session) == Role.Blocked) return Response.Fail(Err.Forbidden);
                    // Kisitli kullanici bilgilendirme ekranindan parolasiz devam eder.
                    if (!(_roles.IsConfigured && RoleOf(session) == Role.Viewer))
                    {
                        var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    }
                    _locks.Unlock(session); _log.Info("Session " + session + " unlocked.");
                    return Response.Success();
                }
                case Cmd.Recover:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    if (string.IsNullOrEmpty(r.NewPassword)) return Response.Fail(Err.Empty);
                    var v = _g.VerifyRecovery(r.RecoveryKey);
                    if (v != VerifyResult.Ok) return Response.Fail(v == VerifyResult.LockedOut ? Err.Locked : Err.Wrong);
                    _g.Set(r.NewPassword);
                    _locks.Unlock(session);
                    _log.Warn("Password reset with recovery key (session " + session + ").");
                    return new Response { Ok = true, Token = NewToken(session) };
                }
                case Cmd.ChangePassword:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    if (string.IsNullOrEmpty(r.NewPassword)) return Response.Fail(Err.Empty);
                    _g.Set(r.NewPassword); return Response.Success();
                }
                case Cmd.RegenRecovery:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    return new Response { Ok = true, RecoveryKey = _g.CreateRecoveryKey() };
                }
                case Cmd.Deactivate:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    step("step.prepare");
                    _store.Mutate(c => { c.Active = false; c.PausedByKey = false; }); // once pasif isaretle, sonra bloklari kaldir (izleyici yeniden uygulamasin)
                    var res = _e.Restore(step);
                    Reconcile();
                    step("step.done");
                    _log.Info("Protection deactivated.");
                    return Result(res);
                }
                case Cmd.StopService:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    _store.Mutate(c => { c.Active = false; c.PausedByKey = false; });
                    _e.Restore();
                    Reconcile();
                    _locks.UnlockAll();
                    _log.Warn("Admin requested service stop.");
                    var hs = StopRequested; if (hs != null) hs();
                    return Response.Success();
                }
                case Cmd.Uninstall:
                {
                    if (RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    _store.Mutate(c => { c.Active = false; c.PausedByKey = false; });
                    _e.Restore();
                    Reconcile();
                    _locks.UnlockAll();
                    _log.Warn("Uninstall approved.");
                    var h = UninstallApproved; if (h != null) h();
                    return Response.Success();
                }
            }

            // Master USB yapilandirmasi: parola henuz yoksa (yeni bilgisayar) kimlik istenmez, varsa yonetici parolasi istenir.
            if (r.Cmd == Cmd.InspectConfig || r.Cmd == Cmd.ImportConfig)
            {
                if (Master == null) return Response.Fail(Err.Unknown);
                if (!IsAdmin(session)) return Response.Fail(Err.Forbidden);
                if (_g.IsSet)
                {
                    if (r.Cmd == Cmd.ImportConfig) { var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err); }
                }
                if (r.Cmd == Cmd.InspectConfig) return Master.Inspect(r.Name, r.MasterPassword);
                var res = Master.Import(r.Name, r.MasterPassword, _sid(session), r.NewUsers);
                if (!res.Ok) return res;
                if (_store.Current.Active) _e.Sync(ActiveProfile());
                Reconcile();
                res.Token = NewToken(session);
                return res;
            }

            // Asagidaki komutlar gecerli bir oturum belirteci ister.
            if (!TokenCommands.Contains(r.Cmd)) return Response.Fail(Err.Unknown);
            if (!ValidToken(r.Token, session)) return Response.Fail(Err.Auth);
            if (AdminCommands.Contains(r.Cmd) && RoleOf(session) != Role.Admin && _roles.IsConfigured) return Response.Fail(Err.Forbidden);
            var cfg = _store.Current;
            switch (r.Cmd)
            {
                case Cmd.Devices:
                    return new Response { Ok = true, Devices = _dev.List().Select(d => new DeviceDto { Id = d.InstanceId, Name = d.Name, Category = d.Category.HasValue ? d.Category.Value.ToString() : null, IsHid = d.IsHid, Disabled = d.Disabled }).ToArray() };
                case Cmd.Checks:
                    return new Response { Ok = true, Checks = _e.Check(Profile.AllCategories).Select(c => new CheckDto { Category = c.Category.ToString(), Item = c.Item, Expected = c.Expected, Actual = c.Actual, Ok = c.Ok }).ToArray() };
                case Cmd.Log:
                    return new Response { Ok = true, Log = _log.Entries.Skip(Math.Max(0, _log.Entries.Count - 400)).Select(x => new LogDto { Time = x.Time.ToString("yyyy-MM-dd HH:mm:ss"), Level = x.Level, Message = x.Message }).ToArray() };
                case Cmd.ClearLog:
                    _log.Clear(); return Response.Success();
                case Cmd.Activate:
                {
                    var p = ActiveProfile();
                    step("step.prepare");
                    var res = _e.Sync(p, step);
                    _store.Mutate(c => { c.Active = true; c.PausedByKey = false; });
                    Reconcile();
                    step("step.watch");
                    step("step.done");
                    _log.Info("Protection activated for active user " + _activeSid() + ": " + string.Join(", ", p.Categories));
                    return Result(res);
                }
                case Cmd.Apply:
                {
                    if (r.Profile == null) return Response.Fail(Err.Empty);
                    var sid = string.IsNullOrEmpty(r.Sid) ? ProfileStore.DefaultSid : r.Sid;
                    _profiles.Set(sid, FromDto(r.Profile));
                    _log.Info("Profile saved for " + sid + ".");
                    if (!cfg.Active) return Response.Success();
                    step("step.prepare");
                    var res = _e.Sync(ActiveProfile(), step);
                    Reconcile();
                    step("step.done");
                    return Result(res);
                }
                case Cmd.GetProfile:
                {
                    var sid = string.IsNullOrEmpty(r.Sid) ? ProfileStore.DefaultSid : r.Sid;
                    return new Response { Ok = true, Profile = ToDto(_profiles.Get(sid)) };
                }
                case Cmd.Apps:
                    return new Response { Ok = true, Apps = AppCatalog().ToArray() };
                case Cmd.CreateMaster:
                {
                    if (Master == null) return Response.Fail(Err.Unknown);
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err); // yapilandirma bu parolayla sifrelenir
                    return Master.Create(r.Drive, r.Password, r.Source);
                }
                case Cmd.RemoveMaster:
                    return Master == null ? Response.Fail(Err.Unknown) : Master.Remove(r.Drive);
                case Cmd.Settings:
                {
                    if (r.Settings == null) return Response.Fail(Err.Empty);
                    _store.Mutate(c => { c.StartWithWindows = r.Settings.StartWithWindows; c.Tamper = r.Settings.Tamper; });
                    _log.Info("Settings updated.");
                    return Response.Success();
                }
                case Cmd.Drives:
                    var drives = _usb.ListDrives().ToArray();
                    if (Master != null) foreach (var d in drives) d.HasMaster = Master.Has(d.Letter);
                    return new Response { Ok = true, Drives = drives };
                case Cmd.PrepareKey:
                {
                    string id, hash;
                    if (!_usb.Prepare(r.Drive, out id, out hash)) return Response.Fail(Err.Usb);
                    _store.Mutate(c => { c.UsbKeyDevice = id; c.UsbKeyHash = hash; });
                    _log.Info("USB unlock key prepared on " + r.Drive + " (" + id + ").");
                    return Response.Success();
                }
                case Cmd.RemoveKey:
                    _store.Mutate(c => { c.UsbKeyDevice = null; c.UsbKeyHash = null; });
                    _log.Info("USB unlock key removed.");
                    return Response.Success();
                case Cmd.Users:
                {
                    var me = _sid(session);
                    // Once istegi yapan yonetici, sonra diger yoneticiler, sonra digerleri.
                    var list = _users.ListLocalUsers()
                        .Select(u => new UserDto { Name = u.Name, Sid = u.Sid, Disabled = u.Disabled, Managed = u.Managed, Role = _roles.GetRole(u.Sid).ToString(),
                            IsCurrent = string.Equals(u.Sid, me, StringComparison.OrdinalIgnoreCase) })
                        .OrderByDescending(u => u.IsCurrent).ThenByDescending(u => u.Role == "Admin").ThenBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToArray();
                    return new Response { Ok = true, Users = list };
                }
                case Cmd.SetRole:
                {
                    Role role; if (!Enum.TryParse(r.RoleName ?? "", out role) || string.IsNullOrEmpty(r.Sid)) return Response.Fail(Err.Empty);
                    if (string.Equals(r.Sid, _sid(session), StringComparison.OrdinalIgnoreCase) && role != Role.Admin) return Response.Fail(Err.Forbidden); // kendini admin'likten dusurme
                    _roles.SetRole(r.Sid, role); _log.Info("Role set: " + r.Sid + " -> " + role);
                    if (cfg.Active) _e.Sync(ActiveProfile());
                    Reconcile();
                    return Response.Success();
                }
                case Cmd.CreateUser:
                {
                    if (string.IsNullOrWhiteSpace(r.Name) || string.IsNullOrEmpty(r.NewPassword)) return Response.Fail(Err.Empty);
                    Role role; if (!Enum.TryParse(r.RoleName ?? "Viewer", out role)) role = Role.Viewer;
                    string sid;
                    if (!_users.Create(r.Name, r.NewPassword, out sid)) return Response.Fail(Err.Internal);
                    _roles.SetRole(sid, role);
                    Reconcile();
                    return new Response { Ok = true, Sid = sid };
                }
                case Cmd.DeleteUser:
                {
                    if (string.IsNullOrEmpty(r.Sid)) return Response.Fail(Err.Empty);
                    if (string.Equals(r.Sid, _sid(session), StringComparison.OrdinalIgnoreCase)) return Response.Fail(Err.Forbidden);
                    if (!_users.IsManaged(r.Sid)) return Response.Fail(Err.Forbidden);
                    if (!_users.Delete(r.Sid)) return Response.Fail(Err.Internal);
                    _roles.Remove(r.Sid);
                    _profiles.Remove(r.Sid);
                    Reconcile();
                    return Response.Success();
                }
                case Cmd.Update:
                {
                    var err = CheckPassword(r.Password); if (err != null) return Response.Fail(err);
                    string ver;
                    if (!Updater.ValidateZip(r.Name, out ver)) return Response.Fail(Err.Usb);
                    var tempExe = Updater.Extract(r.Name);
                    if (tempExe == null) return Response.Fail(Err.Usb);
                    _log.Warn("Update requested from " + r.Name);
                    var hu = UpdateRequested; if (hu != null) hu(tempExe);
                    return Response.Success();
                }
            }
            return Response.Fail(Err.Unknown);
        }

        /// <summary>Gecerli USB anahtari takildiginda: korumayi kapat, parolayi sifirla, tum kilitleri ac.</summary>
        public void OnUsbKeyVerified()
        {
            lock (_lock)
            {
                _log.Warn("Valid USB unlock key detected: deactivating protection and clearing password.");
                _store.Mutate(c => { c.Active = false; c.PausedByKey = false; });
                _e.Restore();
                Reconcile();
                _g.Reset();
                _tokens.Clear();
                _locks.UnlockAll();
            }
            _log.Warn("Service protection relaxed: an administrator can now stop or uninstall GoodByeIO.");
            var h = UsbUnlocked; if (h != null) h();
        }

        /// <summary>Duraklatmayi baslatan anahtar cikarildi: koruma geri gelir.</summary>
        public void OnUsbKeyRemoved()
        {
            lock (_lock)
            {
                if (!_store.Current.PausedByKey) return;
                _store.Mutate(c => { c.Active = true; c.PausedByKey = false; });
                _e.Sync(ActiveProfile());
                Reconcile();
                _resumeId++;
                _log.Warn("USB key removed: protection is on again.");
            }
        }

        StatusDto Status(int session)
        {
            var c = _store.Current;
            return new StatusDto
            {
                Active = c.Active,
                PasswordSet = _g.IsSet,
                HasRecovery = _g.HasRecoveryKey,
                SessionLocked = _locks.IsLocked(session),
                Profile = ToDto(_profiles.Effective(_sid(session), _roles)),
                Settings = new SettingsDto { StartWithWindows = c.StartWithWindows, Tamper = c.Tamper },
                DeviceControlSupported = SafeSupported(),
                UsbKeyConfigured = c.UsbKeyDevice != null && c.UsbKeyHash != null,
                LockRemainingSec = (int)Math.Ceiling(_g.LockRemaining.TotalSeconds),
                Version = Version,
                Role = RoleOf(session).ToString(),
                Monitoring = c.Active,
                KeyOffer = _usb.KeyReady,
                Paused = c.PausedByKey,
                ResumeId = _resumeId,
                KeyOfferId = _usb.KeyOfferId,
                ViolationId = _feed != null ? _feed.Id : 0,
                ViolationKind = _feed != null ? _feed.Kind : null,
                ActiveSid = _activeSid()
            };
        }

        bool SafeSupported() { try { return _dev.IsSupported; } catch { return false; } }

        static Response Result(ApplyResult res)
        {
            return new Response { Ok = res.Success, Error = res.Success ? null : Err.Partial, Failed = res.Failed };
        }

        public static ProfileDto ToDto(Profile p)
        {
            return new ProfileDto { Categories = p.Categories.Select(x => x.ToString()).ToArray(), Devices = p.Devices.ToArray(),
                Apps = p.Apps.ToArray(), Folders = p.Folders.ToArray(), Drives = p.Drives.ToArray(), AllowShell = p.AllowShell };
        }

        public static Profile FromDto(ProfileDto d)
        {
            var cats = (d.Categories ?? new string[0]).Select(x => { Category v; return Enum.TryParse(x ?? "", out v) && Enum.IsDefined(typeof(Category), v) ? (Category?)v : null; })
                .Where(x => x.HasValue).Select(x => x.Value);
            return new Profile(cats, d.Devices, d.Apps, d.Folders, d.Drives, d.AllowShell);
        }

        string CheckPassword(string pw)
        {
            if (!_g.IsSet) return Err.NotSet;
            var v = _g.Verify(pw);
            return v == VerifyResult.Ok ? null : v == VerifyResult.LockedOut ? Err.Locked : Err.Wrong;
        }

        string NewToken(int session)
        {
            var b = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            var t = Convert.ToBase64String(b);
            _tokens[t] = Tuple.Create(session, _clock() + TokenLife);
            return t;
        }

        bool ValidToken(string token, int session)
        {
            Tuple<int, DateTime> v;
            if (string.IsNullOrEmpty(token) || !_tokens.TryGetValue(token, out v)) return false;
            if (v.Item1 != session || v.Item2 < _clock()) { _tokens.Remove(token); return false; }
            _tokens[token] = Tuple.Create(session, _clock() + TokenLife);
            return true;
        }
    }
}
