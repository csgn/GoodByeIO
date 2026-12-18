using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace GoodByeIO.Core
{
    /// <summary>
    /// One tray per session, with no waiting standby copy. If the same version is running a new copy exits at once;
    /// an installed newer version closes copies left from the old one and takes their place.
    /// </summary>
    public sealed class TrayInstance : IDisposable
    {
        Mutex _mutex, _version;
        TrayInstance(Mutex main, Mutex version) { _mutex = main; _version = version; }

        static bool Take(Mutex m, int ms)
        {
            try { return m.WaitOne(ms); }
            catch (AbandonedMutexException) { return true; } // the owner was killed: the mutex is ours now
        }

        /// <param name="installed">Running from the install folder: may close an older version.</param>
        /// <param name="stopStale">Closes the other installed copies in this session.</param>
        /// <returns>null: this copy must exit.</returns>
        public static TrayInstance Acquire(string name, string version, bool installed, Action stopStale)
        {
            using (var gate = new Mutex(false, name + ".Gate")) // two copies must not decide at the same time
            {
                Take(gate, 15000);
                try
                {
                    var marker = name + ".v" + version;
                    Mutex current;
                    bool sameVersionRuns = Mutex.TryOpenExisting(marker, out current);
                    if (sameVersionRuns) current.Dispose();
                    bool replace = installed && !sameVersionRuns;
                    if (replace) stopStale();
                    var main = new Mutex(false, name);
                    if (Take(main, replace ? 5000 : 0)) return new TrayInstance(main, new Mutex(false, marker));
                    main.Dispose();
                    return null;
                }
                finally { try { gate.ReleaseMutex(); } catch (ApplicationException) { } }
            }
        }

        public static bool IsInstalledCopy(string path, string installDir)
        {
            return path != null && path.StartsWith(installDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>GoodByeIO processes running from the install folder in the given session (excluding this one).</summary>
        public static List<int> Running(int session, string installDir)
        {
            var res = new List<int>();
            using (var self = Process.GetCurrentProcess())
                foreach (var p in Process.GetProcessesByName("GoodByeIO"))
                    using (p)
                    {
                        try
                        {
                            if (p.Id != self.Id && p.SessionId == session && IsInstalledCopy(Native.Win32.ProcessPath(p.Id), installDir))
                                res.Add(p.Id);
                        }
                        catch (InvalidOperationException) { } // exited in the meantime
                    }
            return res;
        }

        /// <summary>Must be called from the acquiring thread.</summary>
        public void Dispose()
        {
            if (_mutex == null) return;
            _version.Dispose();
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
            _mutex.Dispose(); _mutex = null;
        }
    }
}
