using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Service
{
    /// <summary>Hangi Windows oturumlarinin GoodByeIO giris kilidinde oldugu.</summary>
    public class SessionLocks
    {
        readonly HashSet<int> _locked = new HashSet<int>();
        public event Action Changed;

        public bool IsLocked(int session) { lock (_locked) return _locked.Contains(session); }
        public bool Any { get { lock (_locked) return _locked.Count > 0; } }
        public int[] All { get { lock (_locked) return _locked.ToArray(); } }

        public void Lock(int session) { bool c; lock (_locked) c = _locked.Add(session); if (c) Raise(); }
        public void Unlock(int session) { bool c; lock (_locked) c = _locked.Remove(session); if (c) Raise(); }
        public void UnlockAll() { bool c; lock (_locked) { c = _locked.Count > 0; _locked.Clear(); } if (c) Raise(); }

        void Raise() { var h = Changed; if (h != null) h(); }
    }
}
