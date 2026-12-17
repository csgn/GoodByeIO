using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Giris kilidi suresince kacis yollarini makine politikasiyla kapatir (Gorev Yoneticisi, Kayit Defteri
    /// Duzenleyicisi, Calistir, komut istemi); kilit kalkinca yedekten eski haline getirir.
    /// </summary>
    public class LockPolicy
    {
        public const string PolicyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string ExplorerPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string CmdPath = @"SOFTWARE\Policies\Microsoft\Windows\System";
        const string BackupPath = @"SOFTWARE\GoodByeIO\LockBackup";

        static readonly string[][] Items =
        {
            new[] { PolicyPath, "DisableTaskMgr" },
            new[] { PolicyPath, "DisableRegistryTools" },
            new[] { ExplorerPath, "NoRun" },
            new[] { CmdPath, "DisableCMD" },
        };

        readonly IRegistry _reg;
        readonly object _lock = new object();

        public LockPolicy(IRegistry reg) { _reg = reg; }

        static string Key(string[] it) { return it[0] + "|" + it[1]; }

        bool Engaged(string[] it)
        {
            return _reg.GetDword(BackupPath, Key(it)) != null || _reg.GetDword(BackupPath, Key(it) + "|absent") != null;
        }

        public void Engage()
        {
            lock (_lock)
                foreach (var it in Items)
                {
                    if (!Engaged(it))
                    {
                        var cur = _reg.GetDword(it[0], it[1]);
                        if (cur.HasValue) _reg.SetDword(BackupPath, Key(it), cur.Value); else _reg.SetDword(BackupPath, Key(it) + "|absent", 1);
                    }
                    _reg.SetDword(it[0], it[1], 1);
                }
        }

        public void Release()
        {
            lock (_lock)
                foreach (var it in Items)
                {
                    if (!Engaged(it)) continue;
                    var orig = _reg.GetDword(BackupPath, Key(it));
                    if (orig.HasValue) _reg.SetDword(it[0], it[1], orig.Value); else _reg.Delete(it[0], it[1]);
                    _reg.Delete(BackupPath, Key(it)); _reg.Delete(BackupPath, Key(it) + "|absent");
                }
        }
    }
}
