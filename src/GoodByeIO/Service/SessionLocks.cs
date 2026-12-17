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
        public event Action<int> Locked;
        public event Action<int> Unlocked;

        public bool IsLocked(int session) { lock (_locked) return _locked.Contains(session); }
        public bool Any { get { lock (_locked) return _locked.Count > 0; } }
        public int[] All { get { lock (_locked) return _locked.ToArray(); } }

        public void Lock(int session)
        {
            bool c; lock (_locked) c = _locked.Add(session);
            if (c) { var h = Locked; if (h != null) h(session); Raise(); }
        }

        public void Unlock(int session)
        {
            bool c; lock (_locked) c = _locked.Remove(session);
            if (c) { var h = Unlocked; if (h != null) h(session); Raise(); }
        }

        public void UnlockAll()
        {
            int[] was; lock (_locked) { was = _locked.ToArray(); _locked.Clear(); }
            if (was.Length == 0) return;
            var h = Unlocked; if (h != null) foreach (var s in was) h(s);
            Raise();
        }

        void Raise() { var h = Changed; if (h != null) h(); }
    }
}
