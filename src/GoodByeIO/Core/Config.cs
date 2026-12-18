using System;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>The service's persistent settings (HKLM\SOFTWARE\GoodByeIO\Config).</summary>
    public class Config
    {
        public const string KeyPath = @"SOFTWARE\GoodByeIO\Config";

        public bool Active;
        public Profile Profile = Profile.Default();
        public bool StartWithWindows = true;
        public bool Tamper = true;
        public string UsbKeyDevice;
        public string UsbKeyHash;
        /// <summary>Protection is paused while the key is plugged in; it comes back when the key is removed.</summary>
        public bool PausedByKey;

        /// <summary>The lock appears only while protection is active. "Start with Windows" only auto-starts the tray.</summary>
        public bool LockRequired { get { return Active; } }

        public static Config Load(IRegistry r)
        {
            var c = new Config();
            c.Active = r.GetDword(KeyPath, "Active") == 1;
            var cats = r.GetString(KeyPath, "Categories");
            var devs = r.GetString(KeyPath, "Devices");
            if (cats != null || devs != null)
            {
                var parsed = (cats ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => { Category v; return Enum.TryParse(x.Trim(), out v) ? (Category?)v : null; })
                    .Where(x => x.HasValue).Select(x => x.Value);
                var dl = (devs ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                c.Profile = new Profile(cats == null ? Profile.AllCategories : parsed, dl);
            }
            var sw = r.GetDword(KeyPath, "StartWithWindows"); if (sw.HasValue) c.StartWithWindows = sw == 1;
            var tp = r.GetDword(KeyPath, "Tamper"); if (tp.HasValue) c.Tamper = tp == 1;
            c.PausedByKey = r.GetDword(KeyPath, "PausedByKey") == 1;
            c.UsbKeyDevice = r.GetString(KeyPath, "UsbKeyDevice");
            c.UsbKeyHash = r.GetString(KeyPath, "UsbKeyHash");
            if (string.IsNullOrEmpty(c.UsbKeyDevice)) c.UsbKeyDevice = null;
            if (string.IsNullOrEmpty(c.UsbKeyHash)) c.UsbKeyHash = null;
            return c;
        }

        public void Save(IRegistry r)
        {
            r.SetDword(KeyPath, "Active", Active ? 1 : 0);
            r.SetString(KeyPath, "Categories", string.Join(",", Profile.Categories.Select(x => x.ToString())));
            r.SetString(KeyPath, "Devices", string.Join("|", Profile.Devices));
            r.SetDword(KeyPath, "StartWithWindows", StartWithWindows ? 1 : 0);
            r.SetDword(KeyPath, "Tamper", Tamper ? 1 : 0);
            r.SetDword(KeyPath, "PausedByKey", PausedByKey ? 1 : 0);
            r.SetString(KeyPath, "UsbKeyDevice", UsbKeyDevice ?? "");
            r.SetString(KeyPath, "UsbKeyHash", UsbKeyHash ?? "");
        }

        public bool SameAs(Config o)
        {
            return o != null && Active == o.Active && Profile.SameAs(o.Profile) && StartWithWindows == o.StartWithWindows
                && Tamper == o.Tamper && PausedByKey == o.PausedByKey
                && (UsbKeyDevice ?? "") == (o.UsbKeyDevice ?? "") && (UsbKeyHash ?? "") == (o.UsbKeyHash ?? "");
        }

        public Config Clone()
        {
            var c = (Config)MemberwiseClone();
            c.Profile = new Profile(Profile.Categories, Profile.Devices);
            return c;
        }
    }
}
