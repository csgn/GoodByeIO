using System;
using System.IO;
using System.Linq;
using Shield.Core;

namespace Shield
{
    public static class CliRunner
    {
        static readonly Category[] All = Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();

        public static int Run(string[] args, ShieldEngine e, PasswordGate g, Logger log, TextReader input, TextWriter output)
        {
            var cmd = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            switch (cmd)
            {
                case "/on":
                    return Report(e.Apply(All), output, "Teslim Modu AÇIK.");
                case "/off":
                    if (!Auth(g, input, output)) return 1;
                    return Report(e.Restore(), output, "Teslim Modu KAPALI.");
                case "/status":
                    foreach (var r in e.Check(All))
                        output.WriteLine((r.Ok ? "OK  " : "--  ") + "[" + r.Category + "] " + r.Item + "  beklenen=" + r.Expected + " gercek=" + r.Actual);
                    output.WriteLine("Aktif: " + e.IsActive);
                    return 0;
                case "/resetpassword":
                    if (g.IsSet && !Auth(g, input, output)) return 1;
                    output.Write("Yeni parola: "); var a = input.ReadLine();
                    output.Write("Tekrar: "); var b = input.ReadLine();
                    if (string.IsNullOrEmpty(a) || a != b) { output.WriteLine("Parolalar eşleşmiyor veya boş."); return 1; }
                    g.Set(a); output.WriteLine("Parola güncellendi."); return 0;
                default:
                    output.WriteLine("Kullanım: shield.exe [/on | /off | /status | /resetpassword]");
                    return 2;
            }
        }

        static bool Auth(PasswordGate g, TextReader input, TextWriter output)
        {
            if (!g.IsSet) return true;
            output.Write("Parola: ");
            var res = g.Verify(input.ReadLine());
            if (res == VerifyResult.Ok) return true;
            output.WriteLine(res == VerifyResult.LockedOut ? "Çok fazla deneme. Bekleyin." : "Yanlış parola.");
            return false;
        }

        static int Report(ApplyResult r, TextWriter output, string okMsg)
        {
            output.WriteLine(r.Success ? okMsg : "Kısmen başarısız: " + r.Failed + " işlem hata verdi. Log'a bakın.");
            return r.Success ? 0 : 1;
        }
    }
}
