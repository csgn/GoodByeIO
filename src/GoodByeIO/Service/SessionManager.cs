using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using GoodByeIO.Core;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>Her kullanici oturumunda tepsi uygulamasini baslatir; kilitliyken kapatilirsa yeniden baslatir.</summary>
    public class SessionManager
    {
        readonly ConfigStore _store; readonly SessionLocks _locks; readonly LockPolicy _policy; readonly Logger _log; readonly string _exe;
        readonly Dictionary<int, IntPtr> _procs = new Dictionary<int, IntPtr>();
        readonly object _lock = new object();
        volatile bool _stopping;

        public SessionManager(ConfigStore store, SessionLocks locks, LockPolicy policy, Logger log, string exePath)
        {
            _store = store; _locks = locks; _policy = policy; _log = log; _exe = exePath;
            _locks.Changed += SyncPolicy;
        }

        void SyncPolicy()
        {
            try { if (_locks.Any) _policy.Engage(); else _policy.Release(); }
            catch (Exception ex) { _log.Error("Lock policy update failed: " + ex.Message); }
        }

        public void OnServiceStart()
        {
            bool boot = Win32.GetTickCount64() < 5UL * 60 * 1000;
            foreach (var id in ActiveSessions())
            {
                if (boot) OnLogon(id);
                else if (_store.Current.StartWithWindows) Launch(id);
            }
            SyncPolicy();
        }

        public void OnLogon(int session)
        {
            var cfg = _store.Current;
            if (cfg.LockRequired) { _locks.Lock(session); _log.Info("Session " + session + " locked at logon."); }
            if (cfg.StartWithWindows || _locks.IsLocked(session)) Launch(session);
        }

        public void OnLogoff(int session)
        {
            _locks.Unlock(session);
            lock (_lock) _procs.Remove(session);
        }

        public void Stop() { _stopping = true; }

        static List<int> ActiveSessions()
        {
            var res = new List<int>();
            IntPtr p; int count;
            if (!Win32.WTSEnumerateSessions(IntPtr.Zero, 0, 1, out p, out count)) return res;
            try
            {
                int size = Marshal.SizeOf(typeof(Win32.WTS_SESSION_INFO));
                for (int i = 0; i < count; i++)
                {
                    var si = (Win32.WTS_SESSION_INFO)Marshal.PtrToStructure(new IntPtr(p.ToInt64() + i * size), typeof(Win32.WTS_SESSION_INFO));
                    if (si.SessionID != 0 && si.State == Win32.WTS_CONNECTSTATE_CLASS.Active) res.Add(si.SessionID);
                }
            }
            finally { Win32.WTSFreeMemory(p); }
            return res;
        }

        public void Launch(int session)
        {
            lock (_lock) { if (_procs.ContainsKey(session)) return; }
            IntPtr userToken = IntPtr.Zero, primary = IntPtr.Zero, env = IntPtr.Zero;
            try
            {
                if (!Win32.WTSQueryUserToken((uint)session, out userToken)) { _log.Warn("No user token for session " + session + " (" + Marshal.GetLastWin32Error() + ")."); return; }
                if (!Win32.DuplicateTokenEx(userToken, 0x02000000 /*MAXIMUM_ALLOWED*/, IntPtr.Zero, 2 /*Impersonation*/, 1 /*Primary*/, out primary)) return;
                Win32.CreateEnvironmentBlock(out env, primary, false);
                var si = new Win32.STARTUPINFO { cb = Marshal.SizeOf(typeof(Win32.STARTUPINFO)), lpDesktop = @"winsta0\default" };
                Win32.PROCESS_INFORMATION pi;
                var cmd = "\"" + _exe + "\" --tray";
                if (!Win32.CreateProcessAsUser(primary, _exe, cmd, IntPtr.Zero, IntPtr.Zero, false, Win32.CREATE_UNICODE_ENVIRONMENT, env, System.IO.Path.GetDirectoryName(_exe), ref si, out pi))
                {
                    _log.Error("Tray launch failed in session " + session + " (" + Marshal.GetLastWin32Error() + ").");
                    return;
                }
                Win32.CloseHandle(pi.hThread);
                lock (_lock) _procs[session] = pi.hProcess;
                _log.Info("Tray started in session " + session + ".");
                var started = DateTime.UtcNow;
                new Thread(() => Watch(session, pi.hProcess, started)) { IsBackground = true }.Start();
            }
            catch (Exception ex) { _log.Error("Tray launch error: " + ex.Message); }
            finally
            {
                if (env != IntPtr.Zero) Win32.DestroyEnvironmentBlock(env);
                if (primary != IntPtr.Zero) Win32.CloseHandle(primary);
                if (userToken != IntPtr.Zero) Win32.CloseHandle(userToken);
            }
        }

        void Watch(int session, IntPtr proc, DateTime started)
        {
            Win32.WaitForSingleObject(proc, 0xFFFFFFFF);
            Win32.CloseHandle(proc);
            lock (_lock) { IntPtr cur; if (_procs.TryGetValue(session, out cur) && cur == proc) _procs.Remove(session); }
            if (_stopping || !_locks.IsLocked(session)) return;
            // Kilitliyken kapatildi: yeniden baslat (cok hizli cikiyorsa geri cekil).
            Thread.Sleep((DateTime.UtcNow - started).TotalSeconds < 3 ? 5000 : 300);
            if (!_stopping && _locks.IsLocked(session)) { _log.Warn("Tray exited while session " + session + " is locked; restarting."); Launch(session); }
        }
    }
}
