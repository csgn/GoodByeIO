using System;
using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    /// <summary>Hangi gruplarin ve hangi tek cihazlarin engellenecegi.</summary>
    public class Profile
    {
        public Profile(IEnumerable<Category> categories, IEnumerable<string> devices)
        {
            Categories = new SortedSet<Category>(categories ?? new Category[0]);
            Devices = new SortedSet<string>(devices ?? new string[0], StringComparer.OrdinalIgnoreCase);
        }

        public static readonly Category[] AllCategories = Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();
        public static Profile Default() { return new Profile(AllCategories, null); }

        public SortedSet<Category> Categories { get; private set; }
        public SortedSet<string> Devices { get; private set; }

        public bool SameAs(Profile o)
        {
            return o != null && Categories.SetEquals(o.Categories) && Devices.SetEquals(o.Devices);
        }
    }
}
