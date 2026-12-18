using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    [DataContract] public class MasterUserDto
    {
        [DataMember] public string Name;
        [DataMember] public string Role;
        [DataMember] public ProfileDto Profile;
    }

    [DataContract] public class MasterAuthDto
    {
        [DataMember] public string Hash;
        [DataMember] public string Salt;
        [DataMember] public string Iter;
        [DataMember] public string RecHash;
        [DataMember] public string RecSalt;
    }

    [DataContract] public class MasterConfigDto
    {
        [DataMember] public int Format;
        [DataMember] public MasterAuthDto Auth;
        [DataMember] public string UsbKeyDevice;
        [DataMember] public string UsbKeyHash;
        [DataMember] public bool StartWithWindows;
        [DataMember] public bool Tamper;
        [DataMember] public bool Active;
        [DataMember] public ProfileDto Default;
        [DataMember] public bool ReplaceProfiles; // single-profile drive: Default applies to everyone
        [DataMember] public MasterUserDto[] Users;
    }

    /// <summary>Master USB: writes setup files + configuration + unlock key, and loads them back.</summary>
    public class MasterUsb
    {
        public const string Folder = UsbKeyFile.Folder;
        public const string ConfigName = "config.json";

        readonly IRegistry _reg; readonly IUsbKeyService _usb; readonly ConfigStore _store; readonly ProfileStore _profiles;
        readonly RoleStore _roles; readonly IUserManager _users; readonly Logger _log; readonly string _exe;
        public Func<string, string> RootOf = drive => drive.TrimEnd('\\') + "\\";

        public MasterUsb(IRegistry reg, IUsbKeyService usb, ConfigStore store, ProfileStore profiles, RoleStore roles, IUserManager users, Logger log, string exePath)
        {
            _reg = reg; _usb = usb; _store = store; _profiles = profiles; _roles = roles; _users = users; _log = log; _exe = exePath;
        }

        string Get(string name) { return _reg.GetString(PasswordGate.AuthPath, name); }

        void Put(string name, string value)
        {
            if (string.IsNullOrEmpty(value)) _reg.Delete(PasswordGate.AuthPath, name); else _reg.SetString(PasswordGate.AuthPath, name, value);
        }

        /// <param name="source">"all" (every account), "default" (default profile only) or the SID of the account whose settings are copied.</param>
        public Response Create(string drive, string password, string source)
        {
            var single = !string.IsNullOrEmpty(source) && source != "all";
            var local = _users.ListLocalUsers();
            if (single && source != ProfileStore.DefaultSid && !local.Any(u => u.Sid == source)) return Response.Fail(Err.Empty);
            string id, hash;
            if (string.IsNullOrEmpty(drive) || !_usb.Prepare(drive, out id, out hash)) return Response.Fail(Err.Usb);
            _store.Mutate(c => { c.UsbKeyDevice = id; c.UsbKeyHash = hash; });
            try
            {
                var root = Path.Combine(RootOf(drive), Folder);
                Directory.CreateDirectory(root);
                var cfg = _store.Current;
                var dto = new MasterConfigDto
                {
                    Format = 1,
                    Auth = new MasterAuthDto { Hash = Get("Hash"), Salt = Get("Salt"), Iter = Get("Iter"), RecHash = Get("RecHash"), RecSalt = Get("RecSalt") },
                    UsbKeyDevice = id, UsbKeyHash = hash,
                    StartWithWindows = cfg.StartWithWindows, Tamper = cfg.Tamper, Active = cfg.Active,
                    Default = CommandHandler.ToDto(single ? _profiles.Get(source) : _profiles.Default),
                    ReplaceProfiles = single,
                    Users = local.Where(u => !single && !u.Disabled).Select(u => new MasterUserDto
                    {
                        Name = u.Name, Role = _roles.GetRole(u.Sid).ToString(), Profile = CommandHandler.ToDto(_profiles.Get(u.Sid))
                    }).ToArray()
                };
                File.WriteAllText(Path.Combine(root, ConfigName), Sealed.Seal(Json.Write(dto), password));
                if (File.Exists(_exe))
                {
                    File.Copy(_exe, Path.Combine(root, "GoodByeIO.exe"), true);
                    if (File.Exists(_exe + ".config")) File.Copy(_exe + ".config", Path.Combine(root, "GoodByeIO.exe.config"), true);
                }
                File.WriteAllText(Path.Combine(root, "install.bat"),
                    "@echo off\r\nstart \"\" \"%~dp0GoodByeIO.exe\" --setup \"%~dp0" + ConfigName + "\"\r\n");
                _log.Info("Master USB created on " + drive + ".");
                return Response.Success();
            }
            catch (Exception ex) { _log.Error("Master USB write failed: " + ex.Message); return Response.Fail(Err.Usb); }
        }

        public bool Has(string drive) { return File.Exists(Path.Combine(RootOf(drive), Folder, ConfigName)); }

        /// <summary>Deletes the Master USB files (only those we wrote); also removes the key registration if it belongs to this drive.</summary>
        public Response Remove(string drive)
        {
            var d = _usb.ListDrives().FirstOrDefault(x => string.Equals(x.Letter, drive, StringComparison.OrdinalIgnoreCase));
            if (d == null) return Response.Fail(Err.Usb);
            try
            {
                var root = RootOf(d.Letter);
                var folder = Path.Combine(root, Folder);
                foreach (var name in new[] { "GoodByeIO.exe", "GoodByeIO.exe.config", ConfigName, "install.bat", UsbKeyFile.FileName })
                    Delete(Path.Combine(folder, name));
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
                // Versions 4.0-4.3 wrote the files to the root.
                if (File.Exists(Path.Combine(root, "goodbyeio-config.json")))
                    foreach (var name in new[] { "goodbyeio-config.json", "kur.bat", "GoodByeIO.exe", "GoodByeIO.exe.config" }) Delete(Path.Combine(root, name));
                Delete(Path.Combine(root, UsbKeyFile.FileName));
                if (string.Equals(_store.Current.UsbKeyDevice, d.DeviceId, StringComparison.OrdinalIgnoreCase))
                    _store.Mutate(c => { c.UsbKeyDevice = null; c.UsbKeyHash = null; });
                _log.Info("Master USB removed from " + d.Letter + ".");
                return Response.Success();
            }
            catch (Exception ex) { _log.Error("Master USB removal failed: " + ex.Message); return Response.Fail(Err.Usb); }
        }

        static void Delete(string file)
        {
            if (!File.Exists(file)) return;
            File.SetAttributes(file, FileAttributes.Normal); // the key is written hidden + read-only
            File.Delete(file);
        }

        MasterConfigDto Read(string path, string password, out string error)
        {
            error = Err.Usb;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) return null;
                var json = Sealed.Open(File.ReadAllText(path), password);
                if (json == null) { error = Err.Wrong; return null; }
                var d = Json.Read<MasterConfigDto>(json);
                if (d == null || d.Format != 1 || d.Auth == null || string.IsNullOrEmpty(d.Auth.Hash) || string.IsNullOrEmpty(d.Auth.Salt)) return null;
                // Broken base64 would permanently break password verification; reject it up front.
                Convert.FromBase64String(d.Auth.Hash); Convert.FromBase64String(d.Auth.Salt);
                return d;
            }
            catch (Exception ex) { _log.Warn("Master config unreadable: " + ex.Message); return null; }
        }

        static UserDto Find(IReadOnlyList<UserDto> local, string name)
        {
            return local.FirstOrDefault(u => string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Accounts in the configuration; an empty Sid means it does not exist on this computer.</summary>
        public Response Inspect(string path, string password)
        {
            string error;
            var d = Read(path, password, out error);
            if (d == null) return Response.Fail(error);
            var local = _users.ListLocalUsers();
            return new Response
            {
                Ok = true,
                ReplaceAll = d.ReplaceProfiles,
                Users = (d.Users ?? new MasterUserDto[0]).Select(u => { var l = Find(local, u.Name); return new UserDto { Name = u.Name, Role = u.Role, Sid = l == null ? null : l.Sid }; }).ToArray()
            };
        }

        public Response Import(string path, string password, string callerSid, NewUserDto[] newUsers)
        {
            string error;
            var d = Read(path, password, out error);
            if (d == null) return Response.Fail(error);
            Put("Hash", d.Auth.Hash); Put("Salt", d.Auth.Salt); Put("Iter", d.Auth.Iter);
            Put("RecHash", d.Auth.RecHash); Put("RecSalt", d.Auth.RecSalt);
            _usb.Disarm(); // a plugged-in key must not turn protection off right after importing
            _store.Mutate(c => { c.UsbKeyDevice = d.UsbKeyDevice; c.UsbKeyHash = d.UsbKeyHash; c.StartWithWindows = d.StartWithWindows; c.Tamper = d.Tamper; });
            if (d.ReplaceProfiles) foreach (var old in _profiles.Sids().ToList()) _profiles.Remove(old);
            if (d.Default != null) _profiles.Default = CommandHandler.FromDto(d.Default);
            _roles.SetRole(callerSid, Role.Admin); // the importer always stays an administrator

            var local = _users.ListLocalUsers();
            var skipped = new List<UserDto>();
            foreach (var u in d.Users ?? new MasterUserDto[0])
            {
                var found = Find(local, u.Name);
                var sid = found == null ? null : found.Sid;
                if (sid == null)
                {
                    var nu = (newUsers ?? new NewUserDto[0]).FirstOrDefault(x => string.Equals(x.Name, u.Name, StringComparison.OrdinalIgnoreCase));
                    if (nu == null || string.IsNullOrEmpty(nu.Password) || !_users.Create(u.Name, nu.Password, out sid)) { skipped.Add(new UserDto { Name = u.Name, Role = u.Role }); continue; }
                }
                if (string.Equals(sid, callerSid, StringComparison.OrdinalIgnoreCase)) continue;
                Role role; if (!Enum.TryParse(u.Role ?? "", out role)) role = Role.Viewer;
                _roles.SetRole(sid, role);
                if (u.Profile != null) _profiles.Set(sid, CommandHandler.FromDto(u.Profile));
            }
            _store.Mutate(c => c.Active = d.Active);
            _log.Warn("Configuration imported from " + path + " (" + skipped.Count + " account(s) skipped).");
            return new Response { Ok = true, Users = skipped.ToArray() };
        }
    }
}
