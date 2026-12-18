using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>Restriction profile per user (SID). Unassigned users fall back to the 'default' profile.</summary>
    public class ProfileStore
    {
        public const string Path = @"SOFTWARE\GoodByeIO\Profiles";
        public const string DefaultSid = "default";
        static readonly string[] Suffixes = { "|c", "|d", "|a", "|f", "|r", "|s", "|x", "|t" };
        readonly IRegistry _reg;

        public ProfileStore(IRegistry reg) { _reg = reg; }

        bool Has(string sid) { return Suffixes.Any(x => _reg.GetString(Path, sid + x) != null); }

        public Profile Get(string sid)
        {
            if (sid != null && Has(sid)) return Read(sid);
            if (sid != DefaultSid && Has(DefaultSid)) return Read(DefaultSid);
            return Profile.Default();
        }

        /// <summary>Profile to apply: administrators are exempt from restrictions.</summary>
        public Profile Effective(string sid, RoleStore roles)
        {
            if (roles.IsConfigured && sid != null && roles.GetRole(sid) == Role.Admin) return Profile.Unrestricted();
            return Get(sid);
        }

        public void Set(string sid, Profile p)
        {
            _reg.SetString(Path, sid + "|c", string.Join(",", p.Categories.Select(x => x.ToString())));
            _reg.SetString(Path, sid + "|d", string.Join("|", p.Devices));
            _reg.SetString(Path, sid + "|a", string.Join("|", p.Apps));
            _reg.SetString(Path, sid + "|f", string.Join("|", p.Folders));
            _reg.SetString(Path, sid + "|r", string.Join("|", p.Drives));
            _reg.SetString(Path, sid + "|s", p.AllowShell ? "1" : "0");
            _reg.SetString(Path, sid + "|x", string.Join("|", p.AllowedDevices));
            _reg.SetString(Path, sid + "|t", string.Join("|", p.AllowedTools));
        }

        public void Remove(string sid) { foreach (var x in Suffixes) _reg.Delete(Path, sid + x); }

        public Profile Default { get { return Get(DefaultSid); } set { Set(DefaultSid, value); } }

        public bool IsConfigured { get { return _reg.ValueNames(Path).Count > 0; } }

        public IReadOnlyList<string> Sids()
        {
            return _reg.ValueNames(Path).Select(n => Suffixes.Any(n.EndsWith) ? n.Substring(0, n.Length - 2) : n)
                .Where(sid => sid != DefaultSid).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static string[] Split(string v) { return (v ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); }

        Profile Read(string sid)
        {
            var c = (_reg.GetString(Path, sid + "|c") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => { Category v; return Enum.TryParse(x.Trim(), out v) && Enum.IsDefined(typeof(Category), v) ? (Category?)v : null; })
                .Where(x => x.HasValue).Select(x => x.Value);
            return new Profile(c, Split(_reg.GetString(Path, sid + "|d")), Split(_reg.GetString(Path, sid + "|a")),
                Split(_reg.GetString(Path, sid + "|f")), Split(_reg.GetString(Path, sid + "|r")), _reg.GetString(Path, sid + "|s") == "1",
                Split(_reg.GetString(Path, sid + "|x")), Split(_reg.GetString(Path, sid + "|t")));
        }
    }
}
