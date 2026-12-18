using System;

namespace GoodByeIO.Service
{
    /// <summary>Kural ihlali olaylari; ayni bildirimi 60 sn icinde tekrar artirmaz (spam engeli).</summary>
    public class ViolationFeed
    {
        static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
        readonly Func<DateTime> _clock;
        readonly object _lock = new object();
        int _id;
        DateTime _last = DateTime.MinValue;
        string _kind;

        public ViolationFeed(Func<DateTime> clock) { _clock = clock; }

        public int Id { get { lock (_lock) return _id; } }
        public string Kind { get { lock (_lock) return _kind; } }

        public void Report(string kind)
        {
            lock (_lock)
            {
                _kind = kind;
                var now = _clock();
                if (now - _last < Window) return;
                _last = now; _id++;
            }
        }
    }
}
