namespace GoodByeIO.Core
{
    public enum PresetKind { Open, Repair, Strict, Custom }

    /// <summary>Ready-made restriction levels. Nothing extra is stored: a profile is recognised by its content.</summary>
    public static class Presets
    {
        static readonly string Desktop = PathTokens.Token + "\\Desktop";

        public static Profile Make(PresetKind kind)
        {
            if (kind == PresetKind.Open) return Profile.Unrestricted();
            var cats = new System.Collections.Generic.List<Category>(Profile.AllCategories);
            if (kind == PresetKind.Repair) cats.Remove(Category.Audio); // speakers stay usable
            return new Profile(cats, null, folders: new[] { Desktop });
        }

        public static PresetKind Match(Profile p)
        {
            foreach (var k in new[] { PresetKind.Open, PresetKind.Repair, PresetKind.Strict })
            {
                var m = Make(k);
                // Strict lets the administrator choose the programs.
                var apps = k == PresetKind.Strict ? p.Apps : null;
                if (p.SameAs(new Profile(m.Categories, m.Devices, apps, m.Folders, m.Drives, m.AllowShell))) return k;
            }
            return PresetKind.Custom;
        }
    }
}
