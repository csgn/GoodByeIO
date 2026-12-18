using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.UI
{
    /// <summary>Hangi Master USB'nin "takildi" diye duyurulacagini tutar.</summary>
    public class UsbAnnouncer
    {
        readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _own = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // bu oturumda yazilan surucu harfleri

        static string Letter(string path) { return path.Substring(0, 2); }

        /// <summary>Bu surucuye biz yaziyoruz: cikarilana kadar duyurulmaz.</summary>
        public void Created(string drive) { _own.Add(Letter(drive)); }

        /// <param name="configs">Takili suruculerde bulunan ayar dosyalari.</param>
        /// <param name="drives">Takili surucu kokleri.</param>
        /// <returns>Yeni duyurulacak dosya ya da null.</returns>
        public string Fresh(IList<string> configs, IList<string> drives)
        {
            _own.IntersectWith(drives.Select(Letter).ToList());
            _seen.RemoveWhere(p => !configs.Contains(p, StringComparer.OrdinalIgnoreCase));
            var fresh = configs.FirstOrDefault(p => !_seen.Contains(p) && !_own.Contains(Letter(p)));
            if (fresh != null) _seen.Add(fresh);
            return fresh;
        }
    }
}
