using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using GoodByeIO.Core;

namespace GoodByeIO.Service
{
    /// <summary>
    /// Internetsiz (zip) guncelleme: zip dogrulanir, gecici klasore acilir; dosyalar --apply-update ile degistirilir.
    /// Eski dosyalar yedeklenir, yeni surum acilmazsa geri konur.
    /// </summary>
    public static class Updater
    {
        public const string ExeName = "GoodByeIO.exe";
        static readonly string[] Files = { ExeName, ExeName + ".config" };

        public static string CurrentVersion { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        public static int Compare(string a, string b)
        {
            Version x, y;
            return Version.TryParse(a, out x) && Version.TryParse(b, out y) ? x.CompareTo(y) : 0;
        }

        static ZipArchiveEntry Entry(ZipArchive z, string name)
        {
            return z.Entries.FirstOrDefault(e => string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Yalnizca bilinen dosyalar yeni bir gecici klasore acilir; exe yolunu dondurur (hata: null).</summary>
        public static string Extract(string zipPath)
        {
            try
            {
                if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)) return null;
                var dir = Path.Combine(Path.GetTempPath(), "GoodByeIO-update-" + Guid.NewGuid().ToString("N"));
                using (var z = ZipFile.OpenRead(zipPath))
                {
                    if (Entry(z, ExeName) == null) return null;
                    Directory.CreateDirectory(dir);
                    foreach (var name in Files)
                    {
                        var e = Entry(z, name);
                        if (e != null) e.ExtractToFile(Path.Combine(dir, name));
                    }
                }
                return Path.Combine(dir, ExeName);
            }
            catch { return null; }
        }

        /// <summary>Zip kokunde gercek bir GoodByeIO.exe var mi? Varsa surumunu dondurur.</summary>
        public static bool ValidateZip(string zipPath, out string version)
        {
            version = null;
            var exe = Extract(zipPath);
            if (exe == null) return false;
            try
            {
                var info = FileVersionInfo.GetVersionInfo(exe);
                if (info.ProductName != "GoodByeIO") return false;
                version = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart).ToString();
                return true;
            }
            finally { try { Directory.Delete(Path.GetDirectoryName(exe), true); } catch { } }
        }

        public class Package { public string Path, Version; }

        // Ayni dosyayi her taramada yeniden acmamak icin (yol + boyut + tarih).
        static readonly System.Collections.Generic.Dictionary<string, string> Versions = new System.Collections.Generic.Dictionary<string, string>();

        /// <summary>Klasordeki zip'lerden, verilen surumden daha yeni olan en yuksek surumlu paket (yoksa null).</summary>
        public static Package FindNewer(string folder, string current)
        {
            Package best = null;
            try
            {
                if (!Directory.Exists(folder)) return null;
                foreach (var zip in Directory.GetFiles(folder, "*.zip"))
                {
                    var info = new FileInfo(zip);
                    if (info.Length > 100L * 1024 * 1024) continue;
                    var key = zip + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
                    string version;
                    lock (Versions)
                        if (!Versions.TryGetValue(key, out version)) { if (!ValidateZip(zip, out version)) version = null; Versions[key] = version; }
                    if (version != null && Compare(version, current) > 0 && (best == null || Compare(version, best.Version) > 0))
                        best = new Package { Path = zip, Version = version };
                }
            }
            catch (Exception) { } // bellek cikarilmis olabilir
            return best;
        }

        /// <summary>Yeni dosyalari yerine koyar; eskiler ".old" olur. Calisan exe silinemez ama adi degistirilebilir.</summary>
        public static void Swap(string srcDir, string installDir)
        {
            foreach (var name in Files)
            {
                var src = Path.Combine(srcDir, name);
                if (!File.Exists(src)) continue;
                var dst = Path.Combine(installDir, name);
                if (File.Exists(dst))
                {
                    var old = dst + ".old";
                    if (File.Exists(old))
                    {
                        // Onceki surumu hala calistiran bir tepsi varsa dosya silinemez; kenara alinir.
                        try { File.Delete(old); }
                        catch (Exception) { File.Move(old, old + "-" + Guid.NewGuid().ToString("N")); }
                    }
                    File.Move(dst, old);
                }
                File.Copy(src, dst);
            }
        }

        public static void Rollback(string installDir)
        {
            foreach (var name in Files)
            {
                var dst = Path.Combine(installDir, name);
                if (!File.Exists(dst + ".old")) continue;
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(dst + ".old", dst);
            }
        }

        /// <summary>--apply-update: servisi durdurur, dosyalari degistirir, baslatir; acilmazsa eski surume doner.</summary>
        public static int ApplyUpdate(string installDir)
        {
            var log = new Logger(GoodByeService.LogPath);
            try
            {
                var srcDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
                Installer.StopAndWait();
                if (Installer.IsRunning()) { log.Error("Update aborted: the service did not stop."); return 3; }
                try
                {
                    Swap(srcDir, installDir);
                    Installer.StartService(); // yeniden baslayan servis tepsiyi kullanici oturumunda acar
                    if (Installer.IsRunning()) { log.Info("Updated to " + CurrentVersion + "."); return 0; }
                    log.Error("Update failed: the new version did not start. Restoring the previous one.");
                }
                catch (Exception ex) { log.Error("Update failed: " + ex.Message); }
                Installer.StopAndWait();
                Rollback(installDir);
                Installer.StartService();
                return 1;
            }
            catch (Exception ex) { log.Error("Update failed: " + ex.Message); Installer.StartService(); return 1; }
        }
    }
}
