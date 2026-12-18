using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    public enum UpdateState { UpToDate, Available, Offline, Failed }

    public class ReleaseInfo
    {
        public string Version, Url, Sha256;
    }

    public class CheckResult
    {
        public UpdateState State;
        public ReleaseInfo Release;
    }

    /// <summary>
    /// Looks for and downloads a new version from GitHub releases (in the UI, with the user's rights).
    /// Installation still goes through the zip updater. The network is used only when the update page is open.
    /// </summary>
    public static class OnlineUpdate
    {
        const string Api = "https://api.github.com/repos/csgn/GoodByeIO/releases?per_page=30";
        const string Downloads = "https://github.com/csgn/GoodByeIO/releases/download/";

        [DataContract] class AssetDto
        {
            [DataMember(Name = "name")] public string Name = null;
            [DataMember(Name = "browser_download_url")] public string Url = null;
            [DataMember(Name = "digest")] public string Digest = null;
        }

        [DataContract] class ReleaseDto
        {
            [DataMember(Name = "tag_name")] public string Tag = null;
            [DataMember(Name = "draft")] public bool Draft = false;
            [DataMember(Name = "assets")] public AssetDto[] Assets = null;
        }

        /// <summary>The highest version whose digest (SHA-256) is known; pre-releases included.</summary>
        public static ReleaseInfo Newest(string json)
        {
            ReleaseInfo best = null;
            foreach (var r in Json.Read<ReleaseDto[]>(json))
            {
                Version v;
                if (r.Draft || r.Tag == null || !Version.TryParse(r.Tag.TrimStart('v'), out v)) continue;
                var version = r.Tag.TrimStart('v');
                var a = (r.Assets ?? new AssetDto[0]).FirstOrDefault(x => x.Name == "GoodByeIO-" + version + ".zip");
                if (a == null || a.Url == null || !a.Url.StartsWith(Downloads, StringComparison.Ordinal)) continue;
                if (a.Digest == null || !a.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) continue;
                if (best == null || Updater.Compare(version, best.Version) > 0)
                    best = new ReleaseInfo { Version = version, Url = a.Url, Sha256 = a.Digest.Substring(7) };
            }
            return best;
        }

        /// <summary>True if no connection could be made (DNS, no network, timeout); false if the server answered.</summary>
        public static bool IsOffline(Exception ex)
        {
            var web = ex as WebException ?? ex.InnerException as WebException;
            return web != null && web.Response == null && web.Status != WebExceptionStatus.ProtocolError;
        }

        public static CheckResult Check(string currentVersion, Func<string, string> get = null)
        {
            try
            {
                var newest = Newest((get ?? Get)(Api));
                if (newest == null || Updater.Compare(newest.Version, currentVersion) <= 0) return new CheckResult { State = UpdateState.UpToDate };
                return new CheckResult { State = UpdateState.Available, Release = newest };
            }
            catch (Exception ex) { return new CheckResult { State = IsOffline(ex) ? UpdateState.Offline : UpdateState.Failed }; }
        }

        class Client : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var r = base.GetWebRequest(address);
                r.Timeout = 15000;
                return r;
            }
        }

        static WebClient NewClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new Client();
            c.Headers[HttpRequestHeader.UserAgent] = "GoodByeIO-updater"; // required by the GitHub API
            return c;
        }

        static string Get(string url) { using (var c = NewClient()) return c.DownloadString(url); }

        public static bool HashMatches(string file, string sha256)
        {
            using (var s = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return string.Equals(BitConverter.ToString(sha.ComputeHash(s)).Replace("-", ""), sha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Downloads the package and verifies its digest; returns the file path (null on mismatch). Network errors are thrown.</summary>
        public static string Download(ReleaseInfo release)
        {
            var dir = Path.Combine(Path.GetTempPath(), "GoodByeIO-download-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "GoodByeIO-" + release.Version + ".zip");
            using (var c = NewClient()) c.DownloadFile(release.Url, file);
            if (HashMatches(file, release.Sha256)) return file;
            File.Delete(file);
            return null;
        }
    }
}
