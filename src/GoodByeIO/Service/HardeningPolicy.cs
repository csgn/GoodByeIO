using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Koruma aktifken makine genelinde yeni hesap acma yollarini (Microsoft hesabi ekleme ve
    /// Ayarlar > Diger kullanicilar sayfasi) kapatir; koruma kapaninca eski haline getirir.
    /// Guvenli Mod veya komut satiri (net user) ile asilabilir; amac normal yollari kapatmak.
    /// </summary>
    public class HardeningPolicy
    {
        const string Sys = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string Exp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string BackupPath = @"SOFTWARE\GoodByeIO\HardenBackup";

        readonly IRegistry _reg;
        readonly object _lock = new object();

        public HardeningPolicy(IRegistry reg) { _reg = reg; }

        bool Engaged { get { return _reg.ValueNames(BackupPath).Count > 0; } }

        public void Engage()
        {
            lock (_lock)
            {
                if (!Engaged)
                {
                    BackupDword(Sys, "NoConnectedUser");
                    BackupString(Exp, "SettingsPageVisibility");
                }
                _reg.SetDword(Sys, "NoConnectedUser", 3);     // Microsoft hesabi ekleme/kullanma engelli
                _reg.SetString(Exp, "SettingsPageVisibility", "hide:otherusers"); // Ayarlar > Diger kullanicilar gizli
            }
        }

        public void Release()
        {
            lock (_lock)
            {
                if (!Engaged) return;
                RestoreDword(Sys, "NoConnectedUser");
                RestoreString(Exp, "SettingsPageVisibility");
            }
        }

        static string K(string path, string name) { return path + "|" + name; }

        void BackupDword(string path, string name)
        {
            var cur = _reg.GetDword(path, name);
            if (cur.HasValue) _reg.SetDword(BackupPath, K(path, name) + "|d", cur.Value);
            else _reg.SetDword(BackupPath, K(path, name) + "|absent", 1);
        }

        void BackupString(string path, string name)
        {
            var cur = _reg.GetString(path, name);
            if (cur != null) _reg.SetString(BackupPath, K(path, name) + "|s", cur);
            else _reg.SetDword(BackupPath, K(path, name) + "|absent", 1);
        }

        void RestoreDword(string path, string name)
        {
            var orig = _reg.GetDword(BackupPath, K(path, name) + "|d");
            if (orig.HasValue) _reg.SetDword(path, name, orig.Value); else _reg.Delete(path, name);
            _reg.Delete(BackupPath, K(path, name) + "|d");
            _reg.Delete(BackupPath, K(path, name) + "|absent");
        }

        void RestoreString(string path, string name)
        {
            var orig = _reg.GetString(BackupPath, K(path, name) + "|s");
            if (orig != null) _reg.SetString(path, name, orig); else _reg.Delete(path, name);
            _reg.Delete(BackupPath, K(path, name) + "|s");
            _reg.Delete(BackupPath, K(path, name) + "|absent");
        }
    }
}
