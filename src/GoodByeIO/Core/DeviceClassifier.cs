using System;

namespace GoodByeIO.Core
{
    public static class DeviceClassifier
    {
        static bool Eq(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static bool Pre(string s, string p) { return s != null && s.StartsWith(p, StringComparison.OrdinalIgnoreCase); }

        public static Category? Classify(string pnpClass, string instanceId, out bool isHid)
        {
            isHid = Eq(pnpClass, "HIDClass") || Eq(pnpClass, "Keyboard") || Eq(pnpClass, "Mouse") || Pre(instanceId, @"HID\");
            if (isHid) return null;
            if (Eq(pnpClass, "DiskDrive") && Pre(instanceId, @"USBSTOR\")) return Category.UsbStorage;
            if (Eq(pnpClass, "CDROM")) return Category.CdDvd;
            // Windows her cikarilabilir bellek bolumu icin de bir WPD kaydi acar (SWD\WPDBUSENUM); onlar telefon degildir.
            if (Eq(pnpClass, "WPD")) return Pre(instanceId, @"SWD\WPDBUSENUM\") ? (Category?)null : Category.Phones;
            if ((Eq(pnpClass, "Printer") || Eq(pnpClass, "PrintQueue")) && (Pre(instanceId, @"USB\") || Pre(instanceId, @"USBPRINT\")))
                return Category.Printers;
            if (Eq(pnpClass, "Net")) return Category.Network;
            if (Eq(pnpClass, "Bluetooth") || Eq(pnpClass, "BluetoothRadio")) return Category.Bluetooth;
            if (Eq(pnpClass, "Camera") || Eq(pnpClass, "Image")) return Category.Camera;
            // Ses uc noktalari: {0.0.1.x} = yakalama (mikrofon), {0.0.0.x} = calma.
            if (Eq(pnpClass, "AudioEndpoint") && instanceId != null && instanceId.IndexOf("{0.0.1.", StringComparison.OrdinalIgnoreCase) >= 0) return Category.Microphone;
            return null;
        }
    }
}
