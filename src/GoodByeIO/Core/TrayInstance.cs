using System;
using System.Threading;

namespace GoodByeIO.Core
{
    /// <summary>
    /// Oturum basina tek tepsi. Servisin actigi ikinci kopya (orn. guncellemeden sonra) cikmaz; calisan kapanana
    /// kadar bekleyip yerini alir, yoksa eski kapaninca tepsi bos kalir.
    /// </summary>
    public sealed class TrayInstance : IDisposable
    {
        Mutex _mutex;
        TrayInstance(Mutex m) { _mutex = m; }

        static bool Take(Mutex m, int ms)
        {
            try { return m.WaitOne(ms); }
            catch (AbandonedMutexException) { return true; } // sahibi zorla kapatilmis: mutex artik bizim
        }

        /// <param name="background">Servis actiysa true: calisan kopya varsa beklenir.</param>
        /// <returns>null: bu kopya cikmali.</returns>
        public static TrayInstance Acquire(string name, bool background)
        {
            var main = new Mutex(false, name);
            if (Take(main, 0)) return new TrayInstance(main);
            if (background)
                using (var standby = new Mutex(false, name + ".Standby"))
                    if (Take(standby, 0)) // yalnizca bir bekleyen olur
                        try
                        {
                            if (Take(main, Timeout.Infinite)) return new TrayInstance(main);
                        }
                        finally { standby.ReleaseMutex(); }
            main.Dispose();
            return null;
        }

        /// <summary>Alan is parcacigindan cagrilmalidir.</summary>
        public void Dispose()
        {
            if (_mutex == null) return;
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
            _mutex.Dispose(); _mutex = null;
        }
    }
}
