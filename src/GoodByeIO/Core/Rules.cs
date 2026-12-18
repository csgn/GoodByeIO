using System.Collections.Generic;
using System.Linq;

namespace GoodByeIO.Core
{
    public enum Category { UsbStorage, CdDvd, Phones, Printers, Network, Bluetooth, Camera, Audio, Screenshot }

    public class RegistryRule
    {
        public Category Category;
        public string Path;
        public string Name;
        public int BlockedValue;
        public int? DefaultValue; // null = varsayilan olarak deger yok -> geri yuklemede silinir
    }

    public class ServiceRule
    {
        public Category Category;
        public string ServiceName;
        public bool StopOnBlock;
    }

    public static class Rules
    {
        const string Svc = @"SYSTEM\CurrentControlSet\Services\";
        const string Pol = @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\";

        static RegistryRule Start(Category c, string svc, int def)
        {
            return new RegistryRule { Category = c, Path = Svc + svc, Name = "Start", BlockedValue = 4, DefaultValue = def };
        }

        static RegistryRule Dword(Category c, string path, string name, int blocked, int? def)
        {
            return new RegistryRule { Category = c, Path = path, Name = name, BlockedValue = blocked, DefaultValue = def };
        }

        static IEnumerable<RegistryRule> Deny(Category c, string guid)
        {
            foreach (var n in new[] { "Deny_Read", "Deny_Write" })
                yield return new RegistryRule { Category = c, Path = Pol + guid, Name = n, BlockedValue = 1, DefaultValue = null };
        }

        public static readonly IReadOnlyList<RegistryRule> Registry = new List<RegistryRule>(
            new[]
            {
                Start(Category.UsbStorage, "USBSTOR", 3),
                Start(Category.UsbStorage, "UASPStor", 3),
                Start(Category.CdDvd, "cdrom", 1),
                Start(Category.Printers, "Spooler", 2),
                Start(Category.Bluetooth, "bthserv", 3),
                Start(Category.Audio, "Audiosrv", 2),
                Start(Category.Audio, "AudioEndpointBuilder", 2),
                Dword(Category.Camera, @"SOFTWARE\Policies\Microsoft\Camera", "AllowCamera", 0, null),
                Dword(Category.Screenshot, @"SOFTWARE\Policies\Microsoft\TabletPC", "DisableSnippingTool", 1, null)
            }
            .Concat(Deny(Category.UsbStorage, "{53f5630d-b6bf-11d0-94f2-00a0c91efb8b}"))
            .Concat(Deny(Category.CdDvd, "{53f56308-b6bf-11d0-94f2-00a0c91efb8b}"))
            .Concat(Deny(Category.Phones, "{6AC27878-A6FA-4155-BA85-F98F491D4F33}"))
            .Concat(Deny(Category.Phones, "{F33FDC04-D1AC-4E8D-9A30-19BBD4B108AE}")));

        public static readonly IReadOnlyList<ServiceRule> Services = new List<ServiceRule>
        {
            new ServiceRule { Category = Category.Printers, ServiceName = "Spooler", StopOnBlock = true },
            new ServiceRule { Category = Category.Bluetooth, ServiceName = "bthserv", StopOnBlock = true },
            new ServiceRule { Category = Category.Audio, ServiceName = "Audiosrv", StopOnBlock = true },
            new ServiceRule { Category = Category.Audio, ServiceName = "AudioEndpointBuilder", StopOnBlock = true }
        };

        static readonly System.Collections.Generic.HashSet<Category> ClassBlockCats =
            new System.Collections.Generic.HashSet<Category> { Category.Network, Category.Bluetooth, Category.Camera };

        /// <summary>Bu kategori, o sinifin tum (mevcut+gelecek) aygitlarini devre disi birakir.</summary>
        public static bool ClassBlock(Category c) { return ClassBlockCats.Contains(c); }

        public static IEnumerable<RegistryRule> For(Category c) { return Registry.Where(r => r.Category == c); }
    }
}
