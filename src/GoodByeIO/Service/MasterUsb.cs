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
        [DataMember] public MasterUserDto[] Users;
    }

    /// <summary>Master USB: kurulum dosyalari + yapilandirma + kilit acma anahtari yazar ve geri yukler.</summary>
    public class MasterUsb
    {
        public const string ConfigName = "goodbyeio-config.json";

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

        public Response Create(string drive)
        {
            string id, hash;
            if (string.IsNullOrEmpty(drive) || !_usb.Prepare(drive, out id, out hash)) return Response.Fail(Err.Usb);
            _store.Mutate(c => { c.UsbKeyDevice = id; c.UsbKeyHash = hash; });
            try
            {
                var root = RootOf(drive);
                var cfg = _store.Current;
                var dto = new MasterConfigDto
                {
                    Format = 1,
                    Auth = new MasterAuthDto { Hash = Get("Hash"), Salt = Get("Salt"), Iter = Get("Iter"), RecHash = Get("RecHash"), RecSalt = Get("RecSalt") },
                    UsbKeyDevice = id, UsbKeyHash = hash,
                    StartWithWindows = cfg.StartWithWindows, Tamper = cfg.Tamper, Active = cfg.Active,
                    Default = CommandHandler.ToDto(_profiles.Default),
                    Users = _users.ListLocalUsers().Where(u => !u.Disabled).Select(u => new MasterUserDto
                    {
                        Name = u.Name, Role = _roles.GetRole(u.Sid).ToString(), Profile = CommandHandler.ToDto(_profiles.Get(u.Sid))
                    }).ToArray()
                };
                File.WriteAllText(Path.Combine(root, ConfigName), Json.Write(dto));
                if (File.Exists(_exe))
                {
                    File.Copy(_exe, Path.Combine(root, "GoodByeIO.exe"), true);
                    if (File.Exists(_exe + ".config")) File.Copy(_exe + ".config", Path.Combine(root, "GoodByeIO.exe.config"), true);
                }
                File.WriteAllText(Path.Combine(root, "kur.bat"),
                    "@echo off\r\nstart \"\" \"%~dp0GoodByeIO.exe\" --setup \"%~dp0" + ConfigName + "\"\r\n");
                _log.Info("Master USB created on " + drive + ".");
                return Response.Success();
            }
            catch (Exception ex) { _log.Error("Master USB write failed: " + ex.Message); return Response.Fail(Err.Usb); }
        }

        MasterConfigDto Read(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) return null;
                var d = Json.Read<MasterConfigDto>(File.ReadAllText(path));
                if (d == null || d.Format != 1 || d.Auth == null || string.IsNullOrEmpty(d.Auth.Hash) || string.IsNullOrEmpty(d.Auth.Salt)) return null;
                // Bozuk base64 parola denetimini kalici olarak kirar; bastan reddet.
                Convert.FromBase64String(d.Auth.Hash); Convert.FromBase64String(d.Auth.Salt);
                return d;
            }
            catch (Exception ex) { _log.Warn("Master config unreadable: " + ex.Message); return null; }
        }

        static UserDto Find(IReadOnlyList<UserDto> local, string name)
        {
            return local.FirstOrDefault(u => string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Yapilandirmadaki hesaplar; Sid bos ise bu bilgisayarda yok demektir.</summary>
        public Response Inspect(string path)
        {
            var d = Read(path);
            if (d == null) return Response.Fail(Err.Usb);
            var local = _users.ListLocalUsers();
            return new Response
            {
                Ok = true,
                Users = (d.Users ?? new MasterUserDto[0]).Select(u => { var l = Find(local, u.Name); return new UserDto { Name = u.Name, Role = u.Role, Sid = l == null ? null : l.Sid }; }).ToArray()
            };
        }

        public Response Import(string path, string callerSid, NewUserDto[] newUsers)
        {
            var d = Read(path);
            if (d == null) return Response.Fail(Err.Usb);
            Put("Hash", d.Auth.Hash); Put("Salt", d.Auth.Salt); Put("Iter", d.Auth.Iter);
            Put("RecHash", d.Auth.RecHash); Put("RecSalt", d.Auth.RecSalt);
            _usb.Disarm(); // takili anahtar yuklemeden hemen sonra korumayi kapatmasin
            _store.Mutate(c => { c.UsbKeyDevice = d.UsbKeyDevice; c.UsbKeyHash = d.UsbKeyHash; c.StartWithWindows = d.StartWithWindows; c.Tamper = d.Tamper; });
            if (d.Default != null) _profiles.Default = CommandHandler.FromDto(d.Default);
            _roles.SetRole(callerSid, Role.Admin); // yukleyen her zaman yonetici kalir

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
