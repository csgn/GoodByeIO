using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.UI
{
    /// <summary>User profile being edited in the UI (not applied yet).</summary>
    public class ProfileDraft
    {
        static HashSet<string> Set(IEnumerable<string> x) { return new HashSet<string>(x ?? new string[0], StringComparer.OrdinalIgnoreCase); }

        public HashSet<string> Categories = Set(null), Devices = Set(null), Apps = Set(null), Folders = Set(null), Drives = Set(null),
            AllowedDevices = Set(null), AllowedTools = Set(null);
        public bool AllowShell;

        public static ProfileDraft From(ProfileDto d)
        {
            if (d == null) return new ProfileDraft();
            return new ProfileDraft { Categories = Set(d.Categories), Devices = Set(d.Devices), Apps = Set(d.Apps), Folders = Set(d.Folders), Drives = Set(d.Drives), AllowShell = d.AllowShell,
                AllowedDevices = Set(d.AllowedDevices), AllowedTools = Set(d.AllowedTools) };
        }

        public ProfileDto ToDto()
        {
            return new ProfileDto { Categories = Categories.ToArray(), Devices = Devices.ToArray(), Apps = Apps.ToArray(), Folders = Folders.ToArray(), Drives = Drives.ToArray(), AllowShell = AllowShell,
                AllowedDevices = AllowedDevices.ToArray(), AllowedTools = AllowedTools.ToArray() };
        }

        static int Diff(HashSet<string> a, HashSet<string> b) { return a.Count(x => !b.Contains(x)) + b.Count(x => !a.Contains(x)); }

        // ---- switches: "on" always means the account can use it ----

        public bool GroupUsable(Category c) { return !Categories.Contains(c.ToString()); }

        public bool DeviceUsable(Category c, string id)
        {
            return Categories.Contains(c.ToString()) ? AllowedDevices.Contains(Core.Profile.Exception(c, id)) : !Devices.Contains(id);
        }

        /// <summary>The group switch says one thing but at least one device says another.</summary>
        public bool Mixed(Category c, IEnumerable<string> ids) { return ids.Any(id => DeviceUsable(c, id) != GroupUsable(c)); }

        public void SetGroup(Category c, bool usable, IEnumerable<string> ids)
        {
            if (usable) Categories.Remove(c.ToString()); else Categories.Add(c.ToString());
            AllowedDevices.RemoveWhere(x => x.StartsWith(c + "=", StringComparison.OrdinalIgnoreCase));
            foreach (var id in ids) Devices.Remove(id);
        }

        public void SetDevice(Category c, string id, bool usable)
        {
            var exception = Core.Profile.Exception(c, id);
            AllowedDevices.Remove(exception); Devices.Remove(id);
            if (Categories.Contains(c.ToString())) { if (usable) AllowedDevices.Add(exception); }
            else if (!usable) Devices.Add(id);
        }

        public bool ToolUsable(string tool) { return AllowShell || AllowedTools.Contains(tool); }

        public void SetAllTools(bool usable) { AllowShell = usable; AllowedTools.Clear(); }

        public void SetTool(string tool, bool usable)
        {
            var open = SystemTools.All.Where(ToolUsable).ToList();
            open.Remove(tool);
            if (usable) open.Add(tool);
            SetAllTools(open.Count == SystemTools.All.Length);
            if (!AllowShell) foreach (var t in open) AllowedTools.Add(t);
        }

        bool _narrowedFromAll; // the list was made by switching folders off while everything was open

        public void SetAllFolders(bool usable, string onlyFolder)
        {
            Folders.Clear(); _narrowedFromAll = false;
            if (!usable) Folders.Add(onlyFolder);
        }

        /// <param name="known">The folders offered on the page; used when "all folders" is narrowed.</param>
        public void SetFolder(string folder, bool usable, IEnumerable<string> known)
        {
            if (usable)
            {
                if (Folders.Count == 0) return;
                Folders.Add(folder);
                if (_narrowedFromAll && Folders.SetEquals(known)) SetAllFolders(true, null); // back where it started
                return;
            }
            if (Folders.Count == 0) { foreach (var k in known) Folders.Add(k); _narrowedFromAll = true; }
            if (Folders.Count > 1) Folders.Remove(folder); // an empty list would mean "everything"
        }

        // ---- presets ----

        public PresetKind Preset { get { return Presets.Match(Service.CommandHandler.FromDto(ToDto())); } }

        public void Use(PresetKind kind)
        {
            if (kind == PresetKind.Custom) return;
            var p = From(Service.CommandHandler.ToDto(Presets.Make(kind)));
            var apps = Apps;
            Categories = p.Categories; Devices = p.Devices; Folders = p.Folders; Drives = p.Drives; AllowShell = p.AllowShell;
            AllowedDevices = p.AllowedDevices; AllowedTools = p.AllowedTools;
            Apps = kind == PresetKind.Strict ? apps : p.Apps;
        }

        public int Changes(ProfileDraft saved)
        {
            return Diff(Categories, saved.Categories) + Diff(Devices, saved.Devices) + Diff(Apps, saved.Apps)
                + Diff(Folders, saved.Folders) + Diff(Drives, saved.Drives)
                + Diff(AllowedDevices, saved.AllowedDevices) + Diff(AllowedTools, saved.AllowedTools) + (AllowShell != saved.AllowShell ? 1 : 0);
        }
    }

    /// <summary>The "what is open, what is blocked" text shown to restricted users.</summary>
    public static class InfoText
    {
        public static string AppName(string path) { return path.Substring(path.LastIndexOf('\\') + 1).Replace(".exe", "").Replace(".EXE", ""); }

        public static string FolderName(string path)
        {
            if (!path.StartsWith(PathTokens.Token, StringComparison.OrdinalIgnoreCase)) return path;
            var rest = path.Substring(PathTokens.Token.Length).TrimStart('\\');
            if (rest.Length == 0) return Strings.T("folder.home");
            var key = "folder." + rest; var name = Strings.T(key);
            return name == key ? rest : name; // well-known folders are localised
        }

    }
}
