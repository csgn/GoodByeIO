using System;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>Bellekteki dogru ayar kopyasi; kayit defteri bunun aynasidir.</summary>
    public class ConfigStore
    {
        readonly IRegistry _reg;
        readonly object _lock = new object();
        Config _cfg;
        public event Action Changed;

        public ConfigStore(IRegistry reg) { _reg = reg; _cfg = Config.Load(reg); }

        public Config Current { get { lock (_lock) return _cfg.Clone(); } }

        public void Mutate(Action<Config> change)
        {
            lock (_lock) { change(_cfg); _cfg.Save(_reg); }
            var h = Changed; if (h != null) h();
        }

        /// <summary>Kayit defterindeki ayarlar disaridan degistiyse bellekteki kopyayi geri yazar.</summary>
        public bool RepairIfTampered()
        {
            lock (_lock)
            {
                Config onDisk;
                try { onDisk = Config.Load(_reg); } catch { onDisk = null; }
                if (_cfg.SameAs(onDisk)) return false;
                _cfg.Save(_reg);
                return true;
            }
        }
    }
}
