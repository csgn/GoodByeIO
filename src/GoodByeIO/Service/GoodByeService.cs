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

        Logger _log; ConfigStore _store; SessionManager _sessions; TamperWatcher _watcher; PipeServer _pipe; LockPolicy _policy;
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
            var usb = new UsbKeyManager(engine, _store, locks, pnp, _log);
            var handler = new CommandHandler(engine, gate, _store, pnp, _log, locks, usb, () => DateTime.Now);
            usb.Verified = handler.OnUsbKeyVerified;
            handler.UninstallApproved += () => { _uninstalling = true; ServiceSecurity.Apply(false, _log); _policy.Release(); };
            handler.UsbUnlocked += () => { _relaxed = true; ServiceSecurity.Apply(false, _log); };
            _store.Changed += () => { if (!_uninstalling && !_relaxed) ServiceSecurity.Apply(_store.Current.Tamper, _log); };

            _sessions = new SessionManager(_store, locks, _policy, _log, System.Reflection.Assembly.GetExecutingAssembly().Location);
            _watcher = new TamperWatcher(engine, _store, _log, () => usb.Busy || _uninstalling, usb.Tick);
            _pipe = new PipeServer(handler, _log);
            _pipe.Start();

            new Thread(() =>
            {
                try
                {
                    var cfg = _store.Current;
                    ServiceSecurity.Apply(cfg.Tamper, _log);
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
                if (d.Reason == SessionChangeReason.SessionLogon) _sessions.OnLogon(d.SessionId);
                else if (d.Reason == SessionChangeReason.SessionLogoff) _sessions.OnLogoff(d.SessionId);
            }
            catch (Exception ex) { _log.Error("Session change failed: " + ex.Message); }
        }

        protected override void OnStop() { Shutdown(); }
        protected override void OnShutdown() { Shutdown(); }

        void Shutdown()
        {
            try
            {
                if (_sessions != null) _sessions.Stop();
                if (_watcher != null) _watcher.Stop();
                if (_pipe != null) _pipe.Stop();
                if (_policy != null) _policy.Release();
                if (_log != null) _log.Info("GoodByeIO service stopped.");
            }
            catch { }
        }
    }
}
