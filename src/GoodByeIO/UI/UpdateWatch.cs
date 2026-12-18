using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    public enum UpdateProgress { Running, Done, Failed }

    /// <summary>Works out the outcome of an update from the service's replies (pure logic).</summary>
    public class UpdateWatch
    {
        readonly string _target, _current;
        readonly int _maxPolls;
        bool _seenDown;
        int _polls, _old;

        public UpdateWatch(string target, string current = null, int maxPolls = 80)
        {
            _target = target; _current = current ?? Updater.CurrentVersion; _maxPolls = maxPolls;
        }

        /// <param name="up">Did the service reply; version: the service's version.</param>
        public UpdateProgress Observe(bool up, string version)
        {
            _polls++;
            if (!up) { _seenDown = true; _old = 0; }
            else if (version == _target && (_seenDown || _target != _current)) return UpdateProgress.Done;
            else if (_seenDown && version != _target && ++_old >= 3) return UpdateProgress.Failed; // rolled back to the old version
            return _polls >= _maxPolls ? UpdateProgress.Failed : UpdateProgress.Running;
        }
    }
}
