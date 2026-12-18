using System;
using System.Collections.Generic;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Rule violation events, per session: the warning goes only to the blocked session. Within one session it does
    /// not count again for 60 s (spam guard).
    /// </summary>
    public class ViolationFeed
    {
        static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
        class Entry { public int Id; public DateTime Last = DateTime.MinValue; public string Kind; }
        readonly Func<DateTime> _clock;
        readonly Dictionary<int, Entry> _sessions = new Dictionary<int, Entry>();

        public ViolationFeed(Func<DateTime> clock) { _clock = clock; }

        public int Id(int session) { lock (_sessions) { Entry e; return _sessions.TryGetValue(session, out e) ? e.Id : 0; } }
        public string Kind(int session) { lock (_sessions) { Entry e; return _sessions.TryGetValue(session, out e) ? e.Kind : null; } }

        public void Report(string kind, int session)
        {
            lock (_sessions)
            {
                Entry e;
                if (!_sessions.TryGetValue(session, out e)) _sessions[session] = e = new Entry();
                e.Kind = kind;
                var now = _clock();
                if (now - e.Last < Window) return;
                e.Last = now; e.Id++;
            }
        }
    }
}
