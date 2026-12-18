using System;

namespace GoodByeIO.Core
{
    /// <summary>A notification sent while Explorer restarts is lost: show it after a delay, once the taskbar is back.</summary>
    public class DelayedNotice
    {
        readonly TimeSpan _delay;
        DateTime? _at;
        public DelayedNotice(TimeSpan delay) { _delay = delay; }

        public void Schedule(DateTime now) { _at = now + _delay; }

        public bool Due(DateTime now, bool shellReady)
        {
            if (!_at.HasValue || now < _at.Value || !shellReady) return false;
            _at = null;
            return true;
        }
    }
}
