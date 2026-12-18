using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Bir kullanicinin kisitlamalari: cihaz gruplari/cihazlar, programlar, klasorler, diskler.</summary>
    public class Profile
    {
        public Profile(IEnumerable<Category> categories, IEnumerable<string> devices,
            IEnumerable<string> apps = null, IEnumerable<string> folders = null, IEnumerable<string> drives = null, bool allowShell = false)
        {
            Categories = new SortedSet<Category>(categories ?? new Category[0]);
            Devices = Set(devices);
            Apps = Set(apps);
            Folders = Set(folders);
            Drives = Set(drives);
            AllowShell = allowShell;
        }

        static SortedSet<string> Set(IEnumerable<string> items)
        {
            return new SortedSet<string>((items ?? new string[0]).Where(x => !string.IsNullOrWhiteSpace(x) && x.IndexOf('|') < 0), StringComparer.OrdinalIgnoreCase);
        }

        public static readonly Category[] AllCategories = Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();
        public static Profile Default() { return new Profile(AllCategories, null); }
        /// <summary>Hicbir kisitlama yok (yonetici).</summary>
        public static Profile Unrestricted() { return new Profile(null, null, null, null, null, true); }

        public SortedSet<Category> Categories { get; private set; }
        public SortedSet<string> Devices { get; private set; }
        /// <summary>Izinli programlar (tam yol). Bos = program kisitlamasi yok.</summary>
        public SortedSet<string> Apps { get; private set; }
        /// <summary>Izinli klasorler. Bos = klasor kisitlamasi yok.</summary>
        public SortedSet<string> Folders { get; private set; }
        /// <summary>Gizlenen disk harfleri ("D").</summary>
        public SortedSet<string> Drives { get; private set; }
        /// <summary>Komut satiri ve sistem araclari serbest mi.</summary>
        public bool AllowShell { get; private set; }

        public bool SameAs(Profile o)
        {
            return o != null && Categories.SetEquals(o.Categories) && Devices.SetEquals(o.Devices) && Apps.SetEquals(o.Apps)
                && Folders.SetEquals(o.Folders) && Drives.SetEquals(o.Drives) && AllowShell == o.AllowShell;
        }
    }
}
