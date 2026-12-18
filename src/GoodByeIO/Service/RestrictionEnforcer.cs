using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;
using GoodByeIO.Core;
using GoodByeIO.Native;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Program blocking for restricted users (process watching), folder/disk blocking (NTFS deny)
    /// and Explorer policies. Every permission written is recorded in the registry and can be undone.
    /// </summary>
    public class RestrictionEnforcer
    {
        public const string AclPath = @"SOFTWARE\GoodByeIO\Acl";
        const string ProfileList = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\";
        const FileSystemRights DenyRights = FileSystemRights.ListDirectory | FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories
            | FileSystemRights.ExecuteFile | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.Delete | FileSystemRights.WriteAttributes;

        readonly ConfigStore _store; readonly ProfileStore _profiles; readonly RoleStore _roles; readonly IUserManager _users;
        readonly IRegistry _reg; readonly AppCatalogScanner _catalog; readonly Logger _log; readonly Action<string, int> _violation;
        readonly object _lock = new object();
        readonly ManualResetEvent _stop = new ManualResetEvent(false);
        readonly Dictionary<string, DateTime> _logged = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly AppGuard.Env _env;
        // For diagnostics: each session's state is logged only when it changes.
        readonly Dictionary<int, string> _state = new Dictionary<int, string>();

        public RestrictionEnforcer(ConfigStore store, ProfileStore profiles, RoleStore roles, IUserManager users, IRegistry reg,
            AppCatalogScanner catalog, Logger log, Action<string, int> violation, string selfExe)
        {
            _store = store; _profiles = profiles; _roles = roles; _users = users; _reg = reg; _catalog = catalog; _log = log; _violation = violation;
            _env = new AppGuard.Env
            {
                WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                ProgramDirs = new[] { Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) },
                Self = selfExe
            };
        }

        /// <summary>The session's user and the processes to scan (narrowed in tests).</summary>
        public Func<int, string> SessionSid = s => Win32.SessionUserSid((uint)s);
        public Func<IEnumerable<Process>> Processes = Process.GetProcesses;

        /// <summary>Disk hiding changed: Explorer reads the settings only at start-up, so it is refreshed for that user.</summary>
        public Action<string> RefreshShell = sid => { };

        // Diagnostics: is the guard thread running, what did it close.
        DateTime _lastRun = DateTime.MinValue;
        int _closed;
        string _lastClosed;

        public IEnumerable<string> Explain()
        {
            var res = new List<string>
            {
                "Protection: " + (_store.Current.Active ? "ON" : _store.Current.PausedByKey ? "PAUSED (USB key)" : "OFF"),
                "Program guard last ran: " + (_lastRun == DateTime.MinValue ? "never" : _lastRun.ToString("HH:mm:ss")) + "; programs closed: " + _closed
                    + (_lastClosed == null ? "" : " (last: " + _lastClosed + ")")
            };
            var sessions = new SortedSet<int>();
            foreach (var p in Processes()) using (p) { try { if (p.SessionId != 0) sessions.Add(p.SessionId); } catch { } }
            foreach (var session in sessions)
            {
                var sid = SessionSid(session);
                if (sid == null) { res.Add("Session " + session + ": no signed-in user"); continue; }
                var name = (ProfileDir(sid) ?? sid).Split('\\').Last();
                if (!IsRestricted(sid)) { res.Add("Session " + session + " (" + name + "): administrator, nothing is blocked"); continue; }
                var p = Expanded(sid);
                res.Add("Session " + session + " (" + name + "): restricted; command line " + (p.AllowShell ? "ALLOWED" : "blocked")
                    + "; programs " + (p.Apps.Count == 0 ? "all" : p.Apps.Count + " allowed") + "; folders " + (p.Folders.Count == 0 ? "all" : p.Folders.Count + " allowed"));
            }
            return res;
        }

        public void Start() { new Thread(Run) { IsBackground = true, Name = "app-guard" }.Start(); }
        public void Stop() { _stop.Set(); }

        bool IsRestricted(string sid) { return sid != null && _roles.IsConfigured && _roles.GetRole(sid) != Role.Admin; }

        string ProfileDir(string sid) { return _reg.GetString(ProfileList + sid, "ProfileImagePath"); }

        Profile Expanded(string sid)
        {
            var p = _profiles.Get(sid);
            var home = ProfileDir(sid);
            Func<IEnumerable<string>, IEnumerable<string>> ex = items => items.Select(x => PathTokens.Expand(x, home)).Where(x => x != null);
            return new Profile(p.Categories, p.Devices, ex(p.Apps), ex(p.Folders), p.Drives, p.AllowShell, p.AllowedDevices, p.AllowedTools);
        }

        // ---------------- program blocking ----------------

        void Run()
        {
            while (!_stop.WaitOne(500))
            {
                try
                {
                    if (_store.Current.Active) GuardProcesses();
                    else Note(0, "Protection is off: no restrictions are applied.");
                }
                catch (Exception ex) { _log.Error("App guard failed: " + ex.Message); }
            }
        }

        void Note(int session, string state)
        {
            string last;
            if (_state.TryGetValue(session, out last) && last == state) return;
            _state[session] = state;
            _log.Info(state);
            if (session != 0) _state.Remove(0);
        }

        Profile SessionProfile(int session)
        {
            var sid = SessionSid(session);
            if (sid == null) { Note(session, "Session " + session + ": no signed-in user found."); return null; }
            if (!IsRestricted(sid)) { Note(session, "Session " + session + " (" + sid + "): administrator, not restricted."); return null; }
            var p = Expanded(sid);
            Note(session, "Session " + session + " (" + sid + "): restricted. Command line " + (p.AllowShell ? "allowed" : "blocked")
                + ", programs " + (p.Apps.Count == 0 ? "all" : p.Apps.Count.ToString()) + ".");
            return p;
        }

        public void GuardProcesses()
        {
            _lastRun = DateTime.Now;
            var bySession = new Dictionary<int, Profile>();
            ICollection<string> catalog = null;
            foreach (var proc in Processes())
                using (proc)
                {
                    try
                    {
                        int session = proc.SessionId;
                        if (session == 0) continue;
                        Profile p;
                        if (!bySession.TryGetValue(session, out p)) bySession[session] = p = SessionProfile(session);
                        if (p == null) continue;
                        var path = Win32.ProcessPath(proc.Id);
                        if (p.Apps.Count > 0 && catalog == null) catalog = _catalog.Paths();
                        if (!AppGuard.ShouldKill(path, p, catalog ?? new string[0], _env)) continue;
                        proc.Kill();
                        _closed++; _lastClosed = path;
                        DateTime last;
                        if (!_logged.TryGetValue(path, out last) || (DateTime.UtcNow - last).TotalSeconds > 30)
                        {
                            _logged[path] = DateTime.UtcNow;
                            _log.Warn("Blocked program in session " + session + ": " + path);
                            if (_violation != null) _violation("app", session);
                        }
                    }
                    catch (InvalidOperationException) { } // the process exited in the meantime
                    catch (Exception ex) { Note(-1, "App guard could not check a process: " + ex.Message); }
                }
        }

        // ---------------- folder / disk blocking ----------------

        static IEnumerable<string> Children(string dir)
        {
            var res = new List<string>();
            try
            {
                foreach (var d in new DirectoryInfo(dir).GetDirectories())
                {
                    var a = d.Attributes;
                    if ((a & FileAttributes.Hidden) != 0 && (a & (FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                    res.Add(d.FullName);
                }
            }
            catch { }
            return res;
        }

        List<string> DeniedFor(string sid)
        {
            var home = ProfileDir(sid);
            var sys = Path.GetPathRoot(_env.WindowsDir);
            var keep = _env.ProgramDirs.Concat(new[] { _env.WindowsDir, Path.Combine(sys, "Recovery"), Path.Combine(sys, "$Recycle.Bin") }).ToList();
            if (home != null) keep.Add(Path.Combine(home, "AppData"));
            return FolderPlan.Denied(Expanded(sid), new FolderPlan.Input
            {
                UserProfile = home,
                SystemRoot = sys,
                FixedRoots = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name).ToArray(),
                Protected = keep.ToArray(),
                Children = Children
            });
        }

        /// <summary>Syncs the permissions with the saved profiles; removes them all while protection is off.</summary>
        public void Reconcile()
        {
            lock (_lock)
            {
                try
                {
                    var want = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var restricted = new List<string>();
                    if (_store.Current.Active)
                        foreach (var u in _users.ListLocalUsers().Where(u => IsRestricted(u.Sid)))
                        {
                            restricted.Add(u.Sid);
                            foreach (var path in DeniedFor(u.Sid)) want.Add(u.Sid + "|" + path);
                        }
                    var have = new HashSet<string>(_reg.ValueNames(AclPath), StringComparer.OrdinalIgnoreCase);
                    foreach (var key in have.Where(k => !want.Contains(k)).ToList())
                        if (SetDeny(key, false)) _reg.Delete(AclPath, key);
                    foreach (var key in want.Where(k => !have.Contains(k)))
                    {
                        _reg.SetDword(AclPath, key, 1); // record first, so it can be undone even if interrupted
                        if (!SetDeny(key, true)) _reg.Delete(AclPath, key);
                    }
                    ApplyExplorerPolicies(restricted);
                }
                catch (Exception ex) { _log.Error("Restriction update failed: " + ex.Message); }
            }
        }

        bool SetDeny(string key, bool add)
        {
            int i = key.IndexOf('|');
            var sid = key.Substring(0, i); var path = key.Substring(i + 1);
            try
            {
                if (!Directory.Exists(path)) return !add;
                DenyAcl.Edit(path, new SecurityIdentifier(sid), DenyRights, add);
                _log.Info((add ? "Access denied: " : "Access restored: ") + path + " (" + sid + ")");
                return true;
            }
            catch (Exception ex) { _log.Warn("Permission change failed for " + path + ": " + ex.Message); return false; }
        }

        // Disk hiding and the Security tab can only be written for signed-in users (hive loaded).
        void ApplyExplorerPolicies(ICollection<string> restricted)
        {
            foreach (var sid in Registry.Users.GetSubKeyNames().Where(n => n.StartsWith("S-1-5-21-") && !n.EndsWith("_Classes")))
            {
                try
                {
                    bool changed;
                    using (var k = Registry.Users.CreateSubKey(sid + @"\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"))
                    {
                        int? oldHide = k.GetValue("NoDrives") as int?, oldNoView = k.GetValue("NoViewOnDrive") as int?;
                        if (restricted.Contains(sid))
                        {
                            int hide, noView;
                            FolderPlan.DriveMasks(_profiles.Get(sid), _env.WindowsDir[0], out hide, out noView);
                            k.SetValue("NoDrives", hide, RegistryValueKind.DWord);
                            k.SetValue("NoViewOnDrive", noView, RegistryValueKind.DWord);
                            k.SetValue("NoSecurityTab", 1, RegistryValueKind.DWord);
                            k.SetValue("NoPropertiesMyComputer", 1, RegistryValueKind.DWord);
                            k.SetValue("NoManageMyComputerVerb", 1, RegistryValueKind.DWord);
                            k.SetValue("GoodByeIO", 1, RegistryValueKind.DWord);
                        }
                        else if (k.GetValue("GoodByeIO") != null)
                        {
                            k.DeleteValue("NoDrives", false); k.DeleteValue("NoViewOnDrive", false); k.DeleteValue("NoSecurityTab", false); k.DeleteValue("NoPropertiesMyComputer", false); k.DeleteValue("NoManageMyComputerVerb", false); k.DeleteValue("GoodByeIO", false);
                        }
                        changed = FolderPlan.MasksChanged(oldHide, oldNoView, k.GetValue("NoDrives") as int? ?? 0, k.GetValue("NoViewOnDrive") as int? ?? 0);
                    }
                    if (changed) RefreshShell(sid);
                }
                catch (Exception ex) { _log.Warn("Explorer policy failed for " + sid + ": " + ex.Message); }
            }
        }
    }
}
