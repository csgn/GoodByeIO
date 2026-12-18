using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    public interface IUserManager
    {
        IReadOnlyList<UserDto> ListLocalUsers();
        bool Create(string name, string password, out string sid);
        bool Delete(string sid);
        bool IsManaged(string sid);
        void MarkManaged(string sid);
    }

    /// <summary>Yerel Windows hesaplarini listeler; GoodByeIO'nun olusturdugu hesaplari acip siler (profili dahil).</summary>
    public class UserManager : IUserManager
    {
        const string ManagedPath = @"SOFTWARE\GoodByeIO\Managed";
        static readonly string[] SystemAccounts = { "Administrator", "DefaultAccount", "Guest", "WDAGUtilityAccount" };
        readonly IRegistry _reg;
        readonly Logger _log;

        public UserManager(IRegistry reg, Logger log) { _reg = reg; _log = log; }

        public bool IsManaged(string sid) { return sid != null && _reg.GetDword(ManagedPath, sid) == 1; }
        public void MarkManaged(string sid) { _reg.SetDword(ManagedPath, sid, 1); }

        public IReadOnlyList<UserDto> ListLocalUsers()
        {
            var res = new List<UserDto>();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, SID, Disabled FROM Win32_UserAccount WHERE LocalAccount=TRUE"))
                    foreach (ManagementObject o in s.Get())
                    {
                        var name = o["Name"] as string;
                        if (name != null && SystemAccounts.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                        var sid = o["SID"] as string;
                        res.Add(new UserDto { Name = name, Sid = sid, Disabled = (o["Disabled"] as bool?) ?? false, Managed = IsManaged(sid) });
                    }
            }
            catch (Exception ex) { _log.Error("User list failed: " + ex.Message); }
            return res;
        }

        public bool Create(string name, string password, out string sid)
        {
            sid = null;
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(new[] { ' ', '\\', '"', '/', '[', ']' }) >= 0) return false;
            if (password != null && password.IndexOf('"') >= 0) return false;
            if (Net("user \"" + name + "\" \"" + (password ?? "") + "\" /add") != 0) return false;
            Net("localgroup Users \"" + name + "\" /add");
            sid = SidOf(name);
            if (sid != null) MarkManaged(sid);
            _log.Info("User created: " + name);
            return sid != null;
        }

        public bool Delete(string sid)
        {
            if (!IsManaged(sid)) { _log.Warn("Refusing to delete non-managed account: " + sid); return false; }
            var name = NameOf(sid);
            if (name == null) { _reg.Delete(ManagedPath, sid); return true; }
            DeleteProfile(sid);
            var ok = Net("user \"" + name + "\" /delete") == 0;
            _reg.Delete(ManagedPath, sid);
            _log.Warn("User deleted: " + name + " (" + ok + ")");
            return ok;
        }

        void DeleteProfile(string sid)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_UserProfile WHERE SID='" + sid.Replace("'", "") + "'"))
                    foreach (ManagementObject o in s.Get()) o.Delete();
            }
            catch (Exception ex) { _log.Warn("Profile delete failed: " + ex.Message); }
        }

        string SidOf(string name)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT SID FROM Win32_UserAccount WHERE LocalAccount=TRUE AND Name='" + name.Replace("'", "") + "'"))
                    foreach (ManagementObject o in s.Get()) return o["SID"] as string;
            }
            catch { }
            return null;
        }

        string NameOf(string sid)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_UserAccount WHERE LocalAccount=TRUE AND SID='" + sid.Replace("'", "") + "'"))
                    foreach (ManagementObject o in s.Get()) return o["Name"] as string;
            }
            catch { }
            return null;
        }

        static int Net(string args)
        {
            var psi = new ProcessStartInfo("net.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode; }
        }
    }
}
