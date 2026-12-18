using System;
using System.IO;
using System.ServiceProcess;
using System.Threading;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    public class GoodByeService : ServiceBase
    {
        public static string LogPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GoodByeIO", "goodbyeio.log"); }
        }

        Logger _log; ConfigStore _store; SessionManager _sessions; TamperWatcher _watcher; PipeServer _pipe; LockPolicy _policy; HardeningPolicy _hardening;
        RestrictionEnforcer _enforcer; Action _syncActive; UsbKeyManager _usb;
        volatile bool _uninstalling, _relaxed;

        public GoodByeService()
        {
            ServiceName = ServiceSecurity.ServiceName;
            CanHandleSessionChangeEvent = true;
            CanStop = true; CanShutdown = true; AutoLog = false;
        }

        protected override void OnStart(string[] args)
        {
            _log = new Logger(LogPath);
            _log.Info("GoodByeIO service starting.");
            var reg = new WindowsRegistry();
            var pnp = new PnpDeviceControl(_log);
            var engine = new ShieldEngine(reg, new WindowsServices(), pnp, _log);
            var gate = new PasswordGate(reg, _log, () => DateTime.Now);
            _store = new ConfigStore(reg);
            var locks = new SessionLocks();
            _policy = new LockPolicy(reg);
            _hardening = new HardeningPolicy(reg);
            var usb = new UsbKeyManager(engine, _store, locks, pnp, _log, reg);
            _usb = usb;
            var roles = new RoleStore(reg);
            var feed = new ViolationFeed(() => DateTime.Now);
            var profiles = new ProfileStore(reg);
            if (!profiles.IsConfigured) profiles.Default = _store.Current.Profile; // v3 -> v4 migration
            var users = new UserManager(reg, _log);
            Func<int, string> sidOf = s => GoodByeIO.Native.Win32.SessionUserSid((uint)s);
            Func<string> activeSid = () => sidOf((int)GoodByeIO.Native.Win32.WTSGetActiveConsoleSessionId());
            var catalog = new AppCatalogScanner(_log);
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            _enforcer = new RestrictionEnforcer(_store, profiles, roles, users, reg, catalog, _log, (kind, session) => feed.Report(kind, session), exe);
            var handler = new CommandHandler(engine, gate, _store, pnp, _log, locks, usb, roles, sidOf, users, feed, profiles, activeSid, () => DateTime.Now);
            handler.RestrictionsChanged += _enforcer.Reconcile;
            handler.Explain = _enforcer.Explain;
            usb.Removed = handler.OnUsbKeyRemoved;
            handler.ProtectionResumed += restrictedToo => ThreadPool.QueueUserWorkItem(_ =>
            {
                try { if (_sessions != null) _sessions.LockResumedSessions(restrictedToo); }
                catch (Exception ex) { _log.Error("Kiosk relock failed: " + ex.Message); }
            });
            usb.RestrictedUser = () => { var sid = activeSid(); return sid == null || (roles.IsConfigured && roles.GetRole(sid) != Role.Admin); };
            handler.AppCatalog = catalog.List;
            handler.Master = new MasterUsb(reg, usb, _store, profiles, roles, users, _log, exe);
            _syncActive = () =>
            {
                if (!_store.Current.Active) return;
                engine.Sync(profiles.Effective(activeSid(), roles));
                _enforcer.Reconcile();
            };
            handler.UninstallApproved += () => { _uninstalling = true; ServiceSecurity.Apply(false, _log); _policy.Release(); };
            handler.UsbUnlocked += () => { _relaxed = true; ServiceSecurity.Apply(false, _log); };
            handler.UpdateRequested += tempExe =>
            {
                _uninstalling = true; ServiceSecurity.Apply(false, _log); _policy.Release(); _hardening.Release();
                try { System.Diagnostics.Process.Start(tempExe, "--apply-update \"" + Installer.InstallDir + "\""); }
                catch (Exception ex) { _log.Error("Update launch failed: " + ex.Message); }
            };
            handler.StopRequested += () =>
            {
                _uninstalling = true; ServiceSecurity.Apply(false, _log); _policy.Release(); _hardening.Release();
                new Thread(() => { Thread.Sleep(600); try { using (var sc = new System.ServiceProcess.ServiceController(ServiceSecurity.ServiceName)) sc.Stop(); } catch (Exception ex) { _log.Error("Self stop failed: " + ex.Message); } }) { IsBackground = true }.Start();
            };
            _store.Changed += () => { if (!_uninstalling && !_relaxed) ServiceSecurity.Apply(_store.Current.Tamper, _log); ApplyHardening(); };

            _sessions = new SessionManager(_store, locks, _policy, _log, exe);
            _enforcer.RefreshShell = sid => _sessions.RestartShell(sid, sidOf);
            _sessions.RoleOfSession = s => { var sid = sidOf(s); return roles.IsConfigured && sid != null ? (Role?)roles.GetRole(sid) : null; };
            _watcher = new TamperWatcher(engine, _store, _log, () => usb.Busy || _uninstalling,
                () => { usb.Tick(); if (_store.Current.Active && _store.Current.Tamper) { try { _hardening.Engage(); } catch { } } },
                () => profiles.Effective(activeSid(), roles),
                // The session behind device/setting tampering is unknown: warn the one at the computer (console).
                kind => feed.Report(kind, (int)GoodByeIO.Native.Win32.WTSGetActiveConsoleSessionId()));
            _pipe = new PipeServer(handler, _log);
            _pipe.Start();

            new Thread(() =>
            {
                try
                {
                    var cfg = _store.Current;
                    ServiceSecurity.Apply(cfg.Tamper, _log);
                    ApplyHardening();
                    _enforcer.Start(); // program blocking starts without waiting for folder permissions, which can take long
                    if (cfg.Active) { _log.Info("Protection is active; enforcing profile."); _syncActive(); }
                    _sessions.OnServiceStart();
                    _watcher.Start();
                }
                catch (Exception ex) { _log.Error("Startup failed: " + ex.Message); }
            }) { IsBackground = true }.Start();
        }

        protected override void OnSessionChange(SessionChangeDescription d)
        {
            try
            {
                switch (d.Reason)
                {
                    case SessionChangeReason.SessionLogon:
                        _sessions.OnLogon(d.SessionId, true); SyncLater(); break;
                    case SessionChangeReason.SessionUnlock:      // lock again in kiosk mode when the Windows lock is opened
                    case SessionChangeReason.ConsoleConnect:
                    case SessionChangeReason.RemoteConnect:
                        _sessions.OnLogon(d.SessionId, false); SyncLater(); break;
                    case SessionChangeReason.SessionLogoff:
                    case SessionChangeReason.ConsoleDisconnect:
                    case SessionChangeReason.RemoteDisconnect:
                        _sessions.OnLogoff(d.SessionId); SyncLater(); break;
                }
            }
            catch (Exception ex) { _log.Error("Session change failed: " + ex.Message); }
        }

        // The active console user changed: apply their profile (without holding up the service control thread).
        void SyncLater()
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { if (_syncActive != null) _syncActive(); }
                catch (Exception ex) { _log.Error("Profile switch failed: " + ex.Message); }
            });
        }

        protected override void OnStop() { Shutdown(); }
        protected override void OnShutdown() { Shutdown(); }

        void ApplyHardening()
        {
            try { if (_store.Current.Active) _hardening.Engage(); else _hardening.Release(); }
            catch (Exception ex) { _log.Error("Hardening policy update failed: " + ex.Message); }
        }

        void Shutdown()
        {
            try
            {
                if (_sessions != null) _sessions.Stop();
                if (_enforcer != null) _enforcer.Stop();
                if (_usb != null) _usb.Open(); // the drive must not stay closed while the service is down
                if (_watcher != null) _watcher.Stop();
                if (_pipe != null) _pipe.Stop();
                if (_policy != null) _policy.Release();
                if (_hardening != null && (_uninstalling || _relaxed)) _hardening.Release();
                if (_log != null) _log.Info("GoodByeIO service stopped.");
            }
            catch { }
        }
    }
}
