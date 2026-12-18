using System;
using System.Collections.Generic;
using System.Linq;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>Kullanici (SID) basina engel profili. Atanmamis kullanici 'default' profiline duser.</summary>
    public class ProfileStore
    {
        public const string Path = @"SOFTWARE\GoodByeIO\Profiles";
        public const string DefaultSid = "default";
        readonly IRegistry _reg;

        public ProfileStore(IRegistry reg) { _reg = reg; }

        static string CKey(string sid) { return sid + "|c"; }
        static string DKey(string sid) { return sid + "|d"; }

        bool Has(string sid) { return _reg.GetString(Path, CKey(sid)) != null || _reg.GetString(Path, DKey(sid)) != null; }

        public Profile Get(string sid)
        {
            if (sid != null && Has(sid)) return Parse(_reg.GetString(Path, CKey(sid)), _reg.GetString(Path, DKey(sid)));
            if (sid != DefaultSid && Has(DefaultSid)) return Parse(_reg.GetString(Path, CKey(DefaultSid)), _reg.GetString(Path, DKey(DefaultSid)));
            return Profile.Default();
        }

        public void Set(string sid, Profile p)
        {
            _reg.SetString(Path, CKey(sid), string.Join(",", p.Categories.Select(x => x.ToString())));
            _reg.SetString(Path, DKey(sid), string.Join("|", p.Devices));
        }

        public Profile Default { get { return Get(DefaultSid); } set { Set(DefaultSid, value); } }

        public bool IsConfigured { get { return _reg.ValueNames(Path).Count > 0; } }

        public IReadOnlyList<string> Sids()
        {
            return _reg.ValueNames(Path).Select(n => n.EndsWith("|c") || n.EndsWith("|d") ? n.Substring(0, n.Length - 2) : n)
                .Where(sid => sid != DefaultSid).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static Profile Parse(string cats, string devs)
        {
            var c = (cats ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => { Category v; return Enum.TryParse(x.Trim(), out v) && Enum.IsDefined(typeof(Category), v) ? (Category?)v : null; })
                .Where(x => x.HasValue).Select(x => x.Value);
            var d = (devs ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            return new Profile(c, d);
        }
    }
}
