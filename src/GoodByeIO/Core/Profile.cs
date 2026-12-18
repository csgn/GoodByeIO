using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>One user's restrictions: device groups/devices, programs, folders, disks.</summary>
    public class Profile
    {
        public Profile(IEnumerable<Category> categories, IEnumerable<string> devices,
            IEnumerable<string> apps = null, IEnumerable<string> folders = null, IEnumerable<string> drives = null, bool allowShell = false,
            IEnumerable<string> allowedDevices = null, IEnumerable<string> allowedTools = null)
        {
            Categories = new SortedSet<Category>(categories ?? new Category[0]);
            Devices = Set(devices);
            Apps = Set(apps);
            Folders = Set(folders);
            Drives = Set(drives);
            AllowShell = allowShell;
            AllowedDevices = Set(allowedDevices);
            AllowedTools = Set(allowedTools);
        }

        static SortedSet<string> Set(IEnumerable<string> items)
        {
            return new SortedSet<string>((items ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x) && x.IndexOf('|') < 0), StringComparer.OrdinalIgnoreCase);
        }

        public static readonly Category[] AllCategories = Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();
        public static Profile Default() { return new Profile(AllCategories, null); }
        /// <summary>No restrictions at all (administrator).</summary>
        public static Profile Unrestricted() { return new Profile(null, null, null, null, null, true); }

        public SortedSet<Category> Categories { get; private set; }
        public SortedSet<string> Devices { get; private set; }
        /// <summary>Allowed programs (full path). Empty = no program restriction.</summary>
        public SortedSet<string> Apps { get; private set; }
        /// <summary>Allowed folders. Empty = no folder restriction.</summary>
        public SortedSet<string> Folders { get; private set; }
        /// <summary>Hidden drive letters ("D").</summary>
        public SortedSet<string> Drives { get; private set; }
        /// <summary>Whether the command line and system tools are allowed.</summary>
        public bool AllowShell { get; private set; }
        /// <summary>Exceptions inside a blocked group, as "Category=InstanceId".</summary>
        public SortedSet<string> AllowedDevices { get; private set; }
        /// <summary>System tools usable although the others are blocked (see <see cref="SystemTools"/>).</summary>
        public SortedSet<string> AllowedTools { get; private set; }

        public static string Exception(Category c, string instanceId) { return c + "=" + instanceId; }

        /// <summary>Devices of this group that stay usable although the group is blocked.</summary>
        public ICollection<string> AllowedIn(Category c)
        {
            var prefix = c + "=";
            return new HashSet<string>(AllowedDevices.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Substring(prefix.Length)), StringComparer.OrdinalIgnoreCase);
        }

        public bool SameAs(Profile o)
        {
            return o != null && Categories.SetEquals(o.Categories) && Devices.SetEquals(o.Devices) && Apps.SetEquals(o.Apps)
                && Folders.SetEquals(o.Folders) && Drives.SetEquals(o.Drives) && AllowShell == o.AllowShell
                && AllowedDevices.SetEquals(o.AllowedDevices) && AllowedTools.SetEquals(o.AllowedTools);
        }
    }
}
