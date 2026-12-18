using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>Arayuzde duzenlenen (henuz uygulanmamis) kullanici profili.</summary>
    public class ProfileDraft
    {
        static HashSet<string> Set(IEnumerable<string> x) { return new HashSet<string>(x ?? new string[0], StringComparer.OrdinalIgnoreCase); }

        public HashSet<string> Categories = Set(null), Devices = Set(null), Apps = Set(null), Folders = Set(null), Drives = Set(null);
        public bool AllowShell;

        public static ProfileDraft From(ProfileDto d)
        {
            if (d == null) return new ProfileDraft();
            return new ProfileDraft { Categories = Set(d.Categories), Devices = Set(d.Devices), Apps = Set(d.Apps), Folders = Set(d.Folders), Drives = Set(d.Drives), AllowShell = d.AllowShell };
        }

        public ProfileDto ToDto()
        {
            return new ProfileDto { Categories = Categories.ToArray(), Devices = Devices.ToArray(), Apps = Apps.ToArray(), Folders = Folders.ToArray(), Drives = Drives.ToArray(), AllowShell = AllowShell };
        }

        static int Diff(HashSet<string> a, HashSet<string> b) { return a.Count(x => !b.Contains(x)) + b.Count(x => !a.Contains(x)); }

        public int Changes(ProfileDraft saved)
        {
            return Diff(Categories, saved.Categories) + Diff(Devices, saved.Devices) + Diff(Apps, saved.Apps)
                + Diff(Folders, saved.Folders) + Diff(Drives, saved.Drives) + (AllowShell != saved.AllowShell ? 1 : 0);
        }
    }

    /// <summary>Kisitli kullaniciya gosterilen "neler acik, neler kapali" metni.</summary>
    public static class InfoText
    {
        public static string AppName(string path) { return path.Substring(path.LastIndexOf('\\') + 1).Replace(".exe", "").Replace(".EXE", ""); }

        public static string FolderName(string path)
        {
            if (!path.StartsWith(PathTokens.Token, StringComparison.OrdinalIgnoreCase)) return path;
            var rest = path.Substring(PathTokens.Token.Length).TrimStart('\\');
            if (rest.Length == 0) return Strings.T("folder.home");
            var key = "folder." + rest; var name = Strings.T(key);
            return name == key ? rest : name; // bilinen klasorler yerellestirilir
        }

    }
}
