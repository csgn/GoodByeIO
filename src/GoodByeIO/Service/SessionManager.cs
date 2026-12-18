using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using GoodByeIO.Core;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Starts the tray app in every user session; restarts it if it is closed while locked.
    /// While locked keeps Explorer (taskbar, Start, Run) closed in that session, and brings it back afterwards.
    /// </summary>
    public class SessionManager
    {
        readonly ConfigStore _store; readonly SessionLocks _locks; readonly LockPolicy _policy; readonly Logger _log; readonly string _exe;
        readonly Dictionary<int, IntPtr> _procs = new Dictionary<int, IntPtr>();
        readonly HashSet<int> _loggingOff = new HashSet<int>();
        static readonly string ExplorerExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        readonly object _lock = new object();
        volatile bool _stopping;
        /// <summary>Role of the session's user (null: old single-password setup).</summary>
        public Func<int, Role?> RoleOfSession = s => null;

        public SessionManager(ConfigStore store, SessionLocks locks, LockPolicy policy, Logger log, string exePath)
        {
            _store = store; _locks = locks; _policy = policy; _log = log; _exe = exePath;
            _locks.Changed += SyncPolicy;
            _locks.Locked += StartExplorerGuard;
            _locks.Unlocked += OnUnlocked;
        }

        bool Restricted(int session) { var r = RoleOfSession(session); return r.HasValue && r.Value != Role.Admin; }

        void StartExplorerGuard(int session)
        {
            new Thread(() =>
            {
                bool logged = false; int n = 0;
                while (!_stopping && _locks.IsLocked(session))
                {
                    try
                    {
                        foreach (var p in Process.GetProcessesByName("explorer").Where(x => x.SessionId == session))
                            using (p)
                            {
                                p.Kill();
                                if (!logged) { _log.Info("Explorer closed in locked session " + session + "."); logged = true; }
                            }
                        // Retry if the tray (lock screen) did not come up; otherwise the screen stays black.
                        if (++n % 6 == 0) { bool hasTray; lock (_lock) hasTray = _procs.ContainsKey(session); if (!hasTray) Launch(session); }
                    }
                    catch (Exception ex) { _log.Warn("Explorer guard: " + ex.Message); }
                    Thread.Sleep(500);
                }
            }) { IsBackground = true, Name = "explorer-guard-" + session }.Start();
        }

        void OnUnlocked(int session)
        {
            lock (_lock) { if (_loggingOff.Remove(session)) return; }
            if (_stopping) return;
            new Thread(() =>
            {
                Thread.Sleep(600); // wait for the guard loop to stop
                try
                {
                    if (Process.GetProcessesByName("explorer").Any(x => x.SessionId == session)) return;
                    var h = StartAsUser(session, ExplorerExe, "\"" + ExplorerExe + "\"");
                    if (h != IntPtr.Zero) { Win32.CloseHandle(h); _log.Info("Explorer restarted in session " + session + "."); }
                }
                catch (Exception ex) { _log.Error("Explorer restart failed: " + ex.Message); }
            }) { IsBackground = true }.Start();
        }

        void SyncPolicy()
        {
            try { if (_locks.Any) _policy.Engage(); else _policy.Release(); }
            catch (Exception ex) { _log.Error("Lock policy update failed: " + ex.Message); }
        }

        public void OnServiceStart()
        {
            bool boot = Win32.GetTickCount64() < 5UL * 60 * 1000;
            var cfg = _store.Current;
            foreach (var id in ActiveSessions())
            {
                if (boot) OnLogon(id, true);
                else if (cfg.Active || cfg.StartWithWindows) Launch(id);
            }
            SyncPolicy();
        }

        /// <param name="newLogon">A real sign-in (only then does a restricted user get the information screen).</param>
        public void OnLogon(int session, bool newLogon)
        {
            var cfg = _store.Current;
            var role = RoleOfSession(session);
            bool exempt = role == Role.Admin;
            bool wants = role != Role.Viewer || newLogon;
            if (cfg.LockRequired && !exempt && wants) { _locks.Lock(session); _log.Info("Session " + session + " locked at logon."); }
            if (cfg.Active || cfg.StartWithWindows || _locks.IsLocked(session)) Launch(session);
        }

        public void OnLogoff(int session)
        {
            if (_locks.IsLocked(session)) lock (_lock) _loggingOff.Add(session);
            _locks.Unlock(session);
            lock (_lock) _procs.Remove(session);
        }

        /// <summary>Restarts this user's Explorer (a session on the lock screen is left alone).</summary>
        public void RestartShell(string sid, Func<int, string> sessionSid)
        {
            foreach (var session in ActiveSessions().Where(s => !_locks.IsLocked(s) && string.Equals(sessionSid(s), sid, StringComparison.OrdinalIgnoreCase)))
            {
                var id = session;
                new Thread(() =>
                {
                    try
                    {
                        foreach (var p in Process.GetProcessesByName("explorer").Where(x => x.SessionId == id)) using (p) p.Kill();
                        Thread.Sleep(1500); // Windows usually reopens it by itself
                        if (_locks.IsLocked(id) || Process.GetProcessesByName("explorer").Any(x => x.SessionId == id)) return;
                        var h = StartAsUser(id, ExplorerExe, "\"" + ExplorerExe + "\"");
                        if (h != IntPtr.Zero) Win32.CloseHandle(h);
                        _log.Info("Explorer refreshed in session " + id + ".");
                    }
                    catch (Exception ex) { _log.Warn("Explorer refresh failed: " + ex.Message); }
                }) { IsBackground = true }.Start();
            }
        }

        /// <summary>Protection is back: accounts that cannot sign in return to the lock screen; restricted ones see the information screen only if restrictedToo.</summary>
        public void LockResumedSessions(bool restrictedToo)
        {
            foreach (var session in ActiveSessions()) OnLogon(session, restrictedToo);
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
            // If the session already has a tray no second one is started; that one is watched instead.
            var proc = IntPtr.Zero;
            foreach (var id in TrayInstance.Running(session, Path.GetDirectoryName(_exe)))
            {
                proc = Win32.OpenForWait(id);
                if (proc == IntPtr.Zero) continue;
                _log.Info("Tray already running in session " + session + " (process " + id + ").");
                break;
            }
            if (proc == IntPtr.Zero)
            {
                proc = StartAsUser(session, _exe, "\"" + _exe + "\" --tray");
                if (proc == IntPtr.Zero) return;
                _log.Info("Tray started in session " + session + ".");
            }
            lock (_lock) _procs[session] = proc;
            var started = DateTime.UtcNow;
            new Thread(() => Watch(session, proc, started)) { IsBackground = true }.Start();
        }

        /// <summary>Starts a process as the user of the session; returns the process handle (Zero on failure).</summary>
        IntPtr StartAsUser(int session, string app, string cmd)
        {
            IntPtr userToken = IntPtr.Zero, primary = IntPtr.Zero, env = IntPtr.Zero;
            try
            {
                if (!Win32.WTSQueryUserToken((uint)session, out userToken)) { _log.Warn("No user token for session " + session + " (" + Marshal.GetLastWin32Error() + ")."); return IntPtr.Zero; }
                if (!Win32.DuplicateTokenEx(userToken, 0x02000000 /*MAXIMUM_ALLOWED*/, IntPtr.Zero, 2 /*Impersonation*/, 1 /*Primary*/, out primary)) return IntPtr.Zero;
                Win32.CreateEnvironmentBlock(out env, primary, false);
                var si = new Win32.STARTUPINFO { cb = Marshal.SizeOf(typeof(Win32.STARTUPINFO)), lpDesktop = @"winsta0\default" };
                Win32.PROCESS_INFORMATION pi;
                if (!Win32.CreateProcessAsUser(primary, app, cmd, IntPtr.Zero, IntPtr.Zero, false, Win32.CREATE_UNICODE_ENVIRONMENT, env, Path.GetDirectoryName(app), ref si, out pi))
                {
                    _log.Error("Process start failed in session " + session + " (" + Marshal.GetLastWin32Error() + "): " + app);
                    return IntPtr.Zero;
                }
                Win32.CloseHandle(pi.hThread);
                return pi.hProcess;
            }
            catch (Exception ex) { _log.Error("Process start error: " + ex.Message); return IntPtr.Zero; }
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
            if (_stopping || !(_locks.IsLocked(session) || (_store.Current.Active && Restricted(session)))) return;
            // Closed while locked: restart it (back off if it keeps exiting quickly).
            Thread.Sleep((DateTime.UtcNow - started).TotalSeconds < 3 ? 5000 : 300);
            if (!_stopping && (_locks.IsLocked(session) || Restricted(session))) { _log.Warn("Tray exited in restricted session " + session + "; restarting."); Launch(session); }
        }
    }
}
