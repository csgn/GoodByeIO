using System.Collections.Generic;
using System.Management;

namespace GoodByeIO.Service
{
    /// <summary>Physical disk -> partition -> drive letter (WMI).</summary>
    public static class DriveQuery
    {
        // In an ASSOCIATORS object path the backslash is written AS IS (doubling it as in WHERE gives "Not found").
        static string Quote(string s) { return s.Replace("'", "\\'"); }

        /// <summary>Drive letters and labels on the disk ("E:" -> "KEY").</summary>
        public static IEnumerable<KeyValuePair<string, string>> LogicalDisks(string diskDeviceId)
        {
            var res = new List<KeyValuePair<string, string>>();
            using (var parts = new ManagementObjectSearcher("ASSOCIATORS OF {Win32_DiskDrive.DeviceID='" + Quote(diskDeviceId) + "'} WHERE AssocClass=Win32_DiskDriveToDiskPartition"))
                foreach (ManagementObject p in parts.Get())
                    using (var lds = new ManagementObjectSearcher("ASSOCIATORS OF {Win32_DiskPartition.DeviceID='" + Quote((string)p["DeviceID"]) + "'} WHERE AssocClass=Win32_LogicalDiskToPartition"))
                        foreach (ManagementObject ld in lds.Get())
                            res.Add(new KeyValuePair<string, string>((string)ld["DeviceID"], ld["VolumeName"] as string ?? ""));
            return res;
        }
    }
}
