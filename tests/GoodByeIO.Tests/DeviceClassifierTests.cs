using GoodByeIO.Core;
using Xunit;

public class DeviceClassifierTests
{
    [Theory]
    [InlineData("HIDClass", @"HID\VID_046D&PID_C52B\7&1", true)]
    [InlineData("Keyboard", @"USB\VID_1&0\a", true)]
    [InlineData("Mouse", @"USB\VID_1&0\b", true)]
    [InlineData("USB", @"HID\X", true)]
    public void Hid_IsProtected(string cls, string id, bool hid)
    {
        bool isHid; var c = DeviceClassifier.Classify(cls, id, out isHid);
        Assert.Equal(hid, isHid); Assert.Null(c);
    }

    [Theory]
    [InlineData("DiskDrive", @"USBSTOR\DISK&VEN_X\123", Category.UsbStorage)]
    [InlineData("CDROM", @"SCSI\CDROM&VEN_NECVMWAR\1", Category.CdDvd)]
    [InlineData("WPD", @"USB\VID_18D1&PID_4EE1\1", Category.Phones)]
    [InlineData("Printer", @"USBPRINT\HP\1", Category.Printers)]
    [InlineData("PrintQueue", @"USB\VID_03F0\1", Category.Printers)]
    public void Maps_To_Category(string cls, string id, Category expected)
    {
        bool isHid; var c = DeviceClassifier.Classify(cls, id, out isHid);
        Assert.False(isHid); Assert.Equal(expected, c);
    }

    [Theory]
    [InlineData("DiskDrive", @"SCSI\DISK&VEN_VMWARE\1")]
    [InlineData("PrintQueue", @"SWD\PRINTENUM\{ABC}")]
    [InlineData(null, null)]
    public void NotUsbOrUnknown_IsNull(string cls, string id)
    {
        bool isHid; Assert.Null(DeviceClassifier.Classify(cls, id, out isHid)); Assert.False(isHid);
    }

    [Theory]
    [InlineData("Net", @"PCI\VEN_8086&DEV_15B8\3", Category.Network)]
    [InlineData("Net", @"USB\VID_0BDA&PID_8152\1", Category.Network)]
    [InlineData("Bluetooth", @"USB\VID_8087&PID_0026\5", Category.Bluetooth)]
    [InlineData("BluetoothRadio", @"USB\X", Category.Bluetooth)]
    [InlineData("Camera", @"USB\VID_046D&PID_0825\A", Category.Camera)]
    [InlineData("Image", @"USB\VID_1\webcam", Category.Camera)]
    public void NewClasses_Map(string cls, string id, Category expected)
    {
        bool isHid; Assert.Equal(expected, DeviceClassifier.Classify(cls, id, out isHid)); Assert.False(isHid);
    }

    [Fact]
    public void BluetoothHid_StaysProtected()
    {
        bool isHid; Assert.Null(DeviceClassifier.Classify("HIDClass", @"BTHENUM\kbd", out isHid)); Assert.True(isHid);
    }
}

public class RemovableVolumeTests
{
    [Xunit.Theory]
    [Xunit.InlineData(@"SWD\WPDBUSENUM\_??_USBSTOR#DISK&VEN_VENDORCO&PROD_PRODUCTCODE#1&0#{53F56307-B6BF-11D0-94F2-00A0C91EFB8B}")]
    [Xunit.InlineData(@"SWD\WPDBUSENUM\{8F9C1A2B-0000-11F0-9A3C-080027000000}#0000000000100000")]
    public void MemoryStickVolume_IsNotAPhone(string id)
    {
        bool hid;
        Xunit.Assert.Null(GoodByeIO.Core.DeviceClassifier.Classify("WPD", id, out hid));
    }

    [Xunit.Fact]
    public void RealPhone_IsStillAPhone()
    {
        bool hid;
        Xunit.Assert.Equal(GoodByeIO.Core.Category.Phones, GoodByeIO.Core.DeviceClassifier.Classify("WPD", @"USB\VID_18D1&PID_4EE1\ABC123", out hid));
    }
}
