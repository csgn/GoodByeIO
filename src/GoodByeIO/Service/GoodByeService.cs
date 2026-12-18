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
            var usb = new UsbKeyManager(engine, _store, locks, pnp, _log);
            var roles = new RoleStore(reg);
            var feed = new ViolationFeed(() => DateTime.Now);
            var handler = new CommandHandler(engine, gate, _store, pnp, _log, locks, usb, roles,
                s => GoodByeIO.Native.Win32.SessionUserSid((uint)s), new UserManager(reg, _log), feed, () => DateTime.Now);
            usb.Verified = handler.OnUsbKeyVerified;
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

            _sessions = new SessionManager(_store, locks, _policy, _log, System.Reflection.Assembly.GetExecutingAssembly().Location);
            _watcher = new TamperWatcher(engine, _store, _log, () => usb.Busy || _uninstalling,
                () => { usb.Tick(); if (_store.Current.Active && _store.Current.Tamper) { try { _hardening.Engage(); } catch { } } },
                kind => feed.Report(kind));
            _pipe = new PipeServer(handler, _log);
            _pipe.Start();

            new Thread(() =>
            {
                try
                {
                    var cfg = _store.Current;
                    ServiceSecurity.Apply(cfg.Tamper, _log);
                    ApplyHardening();
                    if (cfg.Active) { _log.Info("Protection is active; enforcing profile."); engine.Sync(cfg.Profile); }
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
                    case SessionChangeReason.SessionUnlock:      // Windows kilidi acilinca kiosk modda tekrar kilitle
                    case SessionChangeReason.ConsoleConnect:
                    case SessionChangeReason.RemoteConnect:
                        _sessions.OnLogon(d.SessionId); break;
                    case SessionChangeReason.SessionLogoff:
                    case SessionChangeReason.ConsoleDisconnect:
                    case SessionChangeReason.RemoteDisconnect:
                        _sessions.OnLogoff(d.SessionId); break;
                }
            }
            catch (Exception ex) { _log.Error("Session change failed: " + ex.Message); }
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
