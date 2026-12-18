using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace GoodByeIO.Service
{
    /// <summary>Zip tabanli guncelleme: zip'i dogrular, gecici klasore acar; asil degistirme --apply-update ile yapilir.</summary>
    public static class Updater
    {
        public const string ExeName = "GoodByeIO.exe";

        /// <summary>Zip kokunde GoodByeIO.exe var mi? Varsa surumunu dondurur (okunamazsa null).</summary>
        public static bool ValidateZip(string zipPath, out string version)
        {
            version = null;
            try
            {
                if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)) return false;
                using (var z = ZipFile.OpenRead(zipPath))
                {
                    var entry = z.Entries.FirstOrDefault(e => string.Equals(e.FullName, ExeName, StringComparison.OrdinalIgnoreCase));
                    if (entry == null) return false;
                    return true;
                }
            }
            catch { return false; }
        }

        /// <summary>Zip'i yeni bir gecici klasore acar ve icindeki exe'nin yolunu dondurur (hata: null).</summary>
        public static string Extract(string zipPath)
        {
            try
            {
                var dir = Path.Combine(Path.GetTempPath(), "GoodByeIO-update-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                ZipFile.ExtractToDirectory(zipPath, dir);
                var exe = Path.Combine(dir, ExeName);
                return File.Exists(exe) ? exe : null;
            }
            catch { return null; }
        }

        /// <summary>--apply-update: servisi durdurur, yeni dosyalari kurulu dizine kopyalar, servisi baslatir.</summary>
        public static int ApplyUpdate(string installDir)
        {
            try
            {
                var srcDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
                Installer.StopAndWait();
                foreach (var name in new[] { ExeName, ExeName + ".config" })
                {
                    var src = Path.Combine(srcDir, name);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(installDir, name), true);
                }
                Installer.StartService(); // yeniden baslayan servis tepsiyi kullanici oturumunda acar
                return 0;
            }
            catch { return 1; }
        }
    }
}
