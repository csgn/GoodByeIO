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
    /// Offline (zip) update: the zip is verified and extracted to a temp folder; files are replaced with --apply-update.
    /// Old files are backed up and put back if the new version does not start.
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

        /// <summary>Extracts only the known files into a new temp folder; returns the exe path (null on failure).</summary>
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

        /// <summary>Is there a real GoodByeIO.exe at the root of the zip? If so returns its version.</summary>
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

        // So the same file is not reopened on every scan (path + size + date).
        static readonly System.Collections.Generic.Dictionary<string, string> Versions = new System.Collections.Generic.Dictionary<string, string>();

        /// <summary>The highest-versioned package among the folder's zips that is newer than the given version (or null).</summary>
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
            catch (Exception) { } // the drive may have been removed
            return best;
        }

        /// <summary>Puts the new files in place; old ones become ".old". A running exe cannot be deleted but can be renamed.</summary>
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
                        // A tray still running the previous version keeps the file from being deleted; move it aside.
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

        /// <summary>--apply-update: stops the service, replaces the files, starts it; reverts to the old version if it does not start.</summary>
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
                    Installer.StartService(); // the restarted service opens the tray in the user's session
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
