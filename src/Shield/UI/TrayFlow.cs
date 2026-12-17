using System;
using Shield.Core;

namespace Shield.UI
{
    public class TrayFlow
    {
        readonly PasswordGate _g;
        readonly Func<string, string> _ask;
        readonly Logger _log;

        public TrayFlow(PasswordGate g, Func<string, string> askPassword, Logger log) { _g = g; _ask = askPassword; _log = log; }

        public bool CanOpenWindow() { return Gate("Pencereyi açmak için parola"); }
        public bool CanDisable() { return Gate("Teslim Modu'nu kapatmak için parola"); }
        public bool CanExit() { return Gate("Çıkmak için parola"); }

        bool Gate(string prompt)
        {
            if (!_g.IsSet) return FirstRun();
            while (true)
            {
                var pw = _ask(prompt);
                if (pw == null) return false;
                var r = _g.Verify(pw);
                if (r == VerifyResult.Ok) return true;
                if (r == VerifyResult.LockedOut) { _log.Warn("Parola girişi kilitli."); return false; }
            }
        }

        bool FirstRun()
        {
            var a = _ask("İlk kullanım: yeni parola belirleyin");
            if (string.IsNullOrEmpty(a)) return false;
            var b = _ask("Parolayı tekrarlayın");
            if (a != b) { _log.Warn("Parolalar eşleşmedi."); return false; }
            _g.Set(a);
            return true;
        }
    }
}
