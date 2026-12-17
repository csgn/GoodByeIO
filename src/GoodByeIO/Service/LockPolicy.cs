using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>Giris kilidi suresince Gorev Yoneticisini makine politikasiyla kapatir; sonra eski haline getirir.</summary>
    public class LockPolicy
    {
        public const string PolicyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string BackupPath = @"SOFTWARE\GoodByeIO\LockBackup";
        const string Name = "DisableTaskMgr";
        readonly IRegistry _reg;
        readonly object _lock = new object();

        public LockPolicy(IRegistry reg) { _reg = reg; }

        bool Engaged { get { return _reg.GetDword(BackupPath, Name) != null || _reg.GetDword(BackupPath, Name + "|absent") != null; } }

        public void Engage()
        {
            lock (_lock)
            {
                if (!Engaged)
                {
                    var cur = _reg.GetDword(PolicyPath, Name);
                    if (cur.HasValue) _reg.SetDword(BackupPath, Name, cur.Value); else _reg.SetDword(BackupPath, Name + "|absent", 1);
                }
                _reg.SetDword(PolicyPath, Name, 1);
            }
        }

        public void Release()
        {
            lock (_lock)
            {
                if (!Engaged) return;
                var orig = _reg.GetDword(BackupPath, Name);
                if (orig.HasValue) _reg.SetDword(PolicyPath, Name, orig.Value); else _reg.Delete(PolicyPath, Name);
                _reg.Delete(BackupPath, Name); _reg.Delete(BackupPath, Name + "|absent");
            }
        }
    }
}
