using System;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>The authoritative in-memory copy of the settings; the registry mirrors it.</summary>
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

        /// <summary>If the settings in the registry were changed from outside, writes the in-memory copy back.</summary>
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
