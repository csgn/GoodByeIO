using GoodByeIO.Service;

namespace GoodByeIO.UI
{
    public enum UpdateProgress { Running, Done, Failed }

    /// <summary>Guncelleme baslatildiktan sonra servisin yanitlarindan sonucu cikarir (saf mantik).</summary>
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

        /// <param name="up">Servis yanit verdi mi; version: servisin surumu.</param>
        public UpdateProgress Observe(bool up, string version)
        {
            _polls++;
            if (!up) { _seenDown = true; _old = 0; }
            else if (version == _target && (_seenDown || _target != _current)) return UpdateProgress.Done;
            else if (_seenDown && version != _target && ++_old >= 3) return UpdateProgress.Failed; // eski surume donuldu
            return _polls >= _maxPolls ? UpdateProgress.Failed : UpdateProgress.Running;
        }
    }
}
