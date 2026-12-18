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
    /// Kisitli kullanicilar icin program engeli (surec izleme), klasor/disk engeli (NTFS deny izni)
    /// ve Gezgin politikalari. Yazilan her izin kayit defterine islenir ve geri alinabilir.
    /// </summary>
    public class RestrictionEnforcer
    {
        public const string AclPath = @"SOFTWARE\GoodByeIO\Acl";
        const string ProfileList = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\";
        const FileSystemRights DenyRights = FileSystemRights.ListDirectory | FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories
            | FileSystemRights.ExecuteFile | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.Delete | FileSystemRights.WriteAttributes;

        readonly ConfigStore _store; readonly ProfileStore _profiles; readonly RoleStore _roles; readonly IUserManager _users;
        readonly IRegistry _reg; readonly AppCatalogScanner _catalog; readonly Logger _log; readonly Action<string> _violation;
        readonly object _lock = new object();
        readonly ManualResetEvent _stop = new ManualResetEvent(false);
        readonly Dictionary<string, DateTime> _logged = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly AppGuard.Env _env;

        public RestrictionEnforcer(ConfigStore store, ProfileStore profiles, RoleStore roles, IUserManager users, IRegistry reg,
            AppCatalogScanner catalog, Logger log, Action<string> violation, string selfExe)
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

        public void Start() { new Thread(Run) { IsBackground = true, Name = "app-guard" }.Start(); }
        public void Stop() { _stop.Set(); }

        bool IsRestricted(string sid) { return sid != null && _roles.IsConfigured && _roles.GetRole(sid) != Role.Admin; }

        string ProfileDir(string sid) { return _reg.GetString(ProfileList + sid, "ProfileImagePath"); }

        Profile Expanded(string sid)
        {
            var p = _profiles.Get(sid);
            var home = ProfileDir(sid);
            Func<IEnumerable<string>, IEnumerable<string>> ex = items => items.Select(x => PathTokens.Expand(x, home)).Where(x => x != null);
            return new Profile(p.Categories, p.Devices, ex(p.Apps), ex(p.Folders), p.Drives, p.AllowShell);
        }

        // ---------------- program engeli ----------------

        void Run()
        {
            while (!_stop.WaitOne(500))
            {
                try { if (_store.Current.Active) GuardProcesses(); }
                catch (Exception ex) { _log.Error("App guard failed: " + ex.Message); }
            }
        }

        void GuardProcesses()
        {
            var bySession = new Dictionary<int, Profile>();
            ICollection<string> catalog = null;
            foreach (var proc in Process.GetProcesses())
                using (proc)
                {
                    try
                    {
                        int session = proc.SessionId;
                        if (session == 0) continue;
                        Profile p;
                        if (!bySession.TryGetValue(session, out p))
                        {
                            var sid = Win32.SessionUserSid((uint)session);
                            bySession[session] = p = IsRestricted(sid) ? Expanded(sid) : null;
                        }
                        if (p == null) continue;
                        var path = Win32.ProcessPath(proc.Id);
                        if (catalog == null) catalog = _catalog.Paths();
                        if (!AppGuard.ShouldKill(path, p, catalog, _env)) continue;
                        proc.Kill();
                        DateTime last;
                        if (!_logged.TryGetValue(path, out last) || (DateTime.UtcNow - last).TotalSeconds > 30)
                        {
                            _logged[path] = DateTime.UtcNow;
                            _log.Warn("Blocked program in session " + session + ": " + path);
                            if (_violation != null) _violation("app");
                        }
                    }
                    catch { } // surec bu arada kapanmis olabilir
                }
        }

        // ---------------- klasor / disk engeli ----------------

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

        /// <summary>Izinleri kayitli profillerle esitler; koruma kapaliysa hepsini geri alir.</summary>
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
                        _reg.SetDword(AclPath, key, 1); // once kaydet: yarida kalirsa da geri alinabilsin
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
                var dir = new DirectoryInfo(path);
                var sec = dir.GetAccessControl(AccessControlSections.Access);
                var rule = new FileSystemAccessRule(new SecurityIdentifier(sid), DenyRights,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny);
                if (add) sec.AddAccessRule(rule); else sec.RemoveAccessRule(rule);
                dir.SetAccessControl(sec);
                _log.Info((add ? "Access denied: " : "Access restored: ") + path + " (" + sid + ")");
                return true;
            }
            catch (Exception ex) { _log.Warn("Permission change failed for " + path + ": " + ex.Message); return false; }
        }

        // Disk gizleme ve Guvenlik sekmesi: yalnizca oturumu acik (kovani yuklu) kullanicilara yazilabilir.
        void ApplyExplorerPolicies(ICollection<string> restricted)
        {
            foreach (var sid in Registry.Users.GetSubKeyNames().Where(n => n.StartsWith("S-1-5-21-") && !n.EndsWith("_Classes")))
            {
                try
                {
                    using (var k = Registry.Users.CreateSubKey(sid + @"\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer"))
                    {
                        if (restricted.Contains(sid))
                        {
                            int mask = 0;
                            foreach (var d in _profiles.Get(sid).Drives) { int bit = char.ToUpperInvariant(d[0]) - 'A'; if (bit >= 0 && bit < 26 && bit != 2) mask |= 1 << bit; }
                            k.SetValue("NoDrives", mask, RegistryValueKind.DWord);
                            k.SetValue("NoSecurityTab", 1, RegistryValueKind.DWord);
                            k.SetValue("GoodByeIO", 1, RegistryValueKind.DWord);
                        }
                        else if (k.GetValue("GoodByeIO") != null)
                        {
                            k.DeleteValue("NoDrives", false); k.DeleteValue("NoSecurityTab", false); k.DeleteValue("GoodByeIO", false);
                        }
                    }
                }
                catch (Exception ex) { _log.Warn("Explorer policy failed for " + sid + ": " + ex.Message); }
            }
        }
    }
}
