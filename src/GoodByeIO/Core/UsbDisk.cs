using System;

namespace GoodByeIO.Core
{
    public static class UsbDisk
    {
        static bool Pre(string s, string p) { return s != null && s.StartsWith(p, StringComparison.OrdinalIgnoreCase); }

        /// <summary>UASP sticks show up with a "SCSI" interface; if the parent device is USB it is still a USB disk.</summary>
        public static bool IsUsb(string interfaceType, string pnpId, string parentId)
        {
            return string.Equals(interfaceType, "USB", StringComparison.OrdinalIgnoreCase)
                || Pre(pnpId, @"USBSTOR\") || Pre(parentId, @"USB\") || Pre(parentId, @"USBSTOR\");
        }
    }
}
