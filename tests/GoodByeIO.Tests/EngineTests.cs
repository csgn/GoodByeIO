using System.Linq;
using GoodByeIO.Core;
using Xunit;

public class EngineTests
{
    const string Usb = @"SYSTEM\CurrentControlSet\Services\USBSTOR";
    const string Uasp = @"SYSTEM\CurrentControlSet\Services\UASPStor";
    const string Cd = @"SYSTEM\CurrentControlSet\Services\cdrom";
    const string CdPol = @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f56308-b6bf-11d0-94f2-00a0c91efb8b}";

    FakeRegistry reg = new FakeRegistry();
    FakeServices svc = new FakeServices();
    FakeDevices dev = new FakeDevices();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shield-t", "e.log"));
    ShieldEngine E() { return new ShieldEngine(reg, svc, dev, log); }
    static Category[] U = { Category.UsbStorage };

    [Fact]
    public void Apply_SetsBlockedValuesAndBacksUpOriginals()
    {
        reg.SetDword(Usb, "Start", 3);
        var r = E().Apply(U);
        Assert.True(r.Success);
        Assert.Equal(4, reg.GetDword(Usb, "Start"));
        Assert.Equal(3, reg.GetDword(ShieldEngine.BackupPath, Usb + "|Start"));
    }

    [Fact]
    public void Apply_Twice_DoesNotOverwriteBackup()
    {
        reg.SetDword(Usb, "Start", 3);
        var e = E(); e.Apply(U); e.Apply(U);
        Assert.Equal(3, reg.GetDword(ShieldEngine.BackupPath, Usb + "|Start"));
        e.Restore();
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
    }

    [Fact]
    public void Restore_RestoresOriginalValues()
    {
        reg.SetDword(Usb, "Start", 3); reg.SetDword(Uasp, "Start", 3);
        var e = E(); e.Apply(U); e.Restore();
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
        Assert.Equal(3, reg.GetDword(Uasp, "Start"));
        Assert.False(e.IsActive);
    }

    [Fact]
    public void Restore_DeletesValuesThatWereAbsent()
    {
        var e = E(); e.Apply(new[] { Category.CdDvd });
        Assert.Equal(1, reg.GetDword(CdPol, "Deny_Read"));
        e.Restore();
        Assert.Null(reg.GetDword(CdPol, "Deny_Read"));
        Assert.Null(reg.GetDword(CdPol, "Deny_Write"));
    }

    [Fact]
    public void Restore_WithoutBackup_FallsBackToRuleDefaults_NoThrow()
    {
        reg.SetDword(Usb, "Start", 4); reg.SetDword(CdPol, "Deny_Read", 1);
        var r = E().Restore();
        Assert.True(r.Success);
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
        Assert.Null(reg.GetDword(CdPol, "Deny_Read"));
    }

    [Fact]
    public void Apply_WhenOneWriteThrows_ContinuesAndReportsPartial()
    {
        reg.ThrowOnPath.Add(Usb);
        var r = E().Apply(U);
        Assert.False(r.Success); Assert.Equal(1, r.Failed);
        Assert.Equal(4, reg.GetDword(Uasp, "Start"));
        Assert.Contains(log.Entries, x => x.Level == "ERROR");
    }

    [Fact]
    public void Apply_StopsSpoolerService()
    {
        E().Apply(new[] { Category.Printers });
        Assert.False(svc.IsRunning("Spooler"));
    }

    [Fact]
    public void Restore_StartsSpoolerAgain()
    {
        reg.SetDword(@"SYSTEM\CurrentControlSet\Services\Spooler", "Start", 2);
        var e = E(); e.Apply(new[] { Category.Printers }); e.Restore();
        Assert.True(svc.IsRunning("Spooler"));
        Assert.Equal(2, reg.GetDword(@"SYSTEM\CurrentControlSet\Services\Spooler", "Start"));
    }

    [Fact]
    public void Check_ReportsExpectedVsActualPerRule()
    {
        reg.SetDword(Usb, "Start", 3);
        var e = E();
        Assert.All(e.Check(U), r => Assert.False(r.Ok));
        e.Apply(U);
        var rows = e.Check(U);
        Assert.Equal(4, rows.Count);
        Assert.All(rows, r => { Assert.True(r.Ok); Assert.Equal(r.Expected, r.Actual); });
    }

    [Fact]
    public void Check_AfterRestore_AllNotBlocked()
    {
        var e = E(); var all = System.Enum.GetValues(typeof(Category)).Cast<Category>().ToArray();
        e.Apply(all); Assert.All(e.Check(all), r => Assert.True(r.Ok));
        e.Restore(); Assert.All(e.Check(all), r => Assert.False(r.Ok));
    }

    [Fact]
    public void Apply_OnlySelectedCategories_LeavesOthersUntouched()
    {
        E().Apply(U);
        Assert.Null(reg.GetDword(Cd, "Start"));
        Assert.True(svc.IsRunning("Spooler"));
    }

    [Fact]
    public void BlockDevice_DisablesAndPersistsId()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = @"USB\VID_1&2\A", Name = "Flash", Category = Category.UsbStorage });
        var e = E();
        Assert.True(e.BlockDevice(@"USB\VID_1&2\A"));
        Assert.True(dev.Devices[0].Disabled);
        Assert.Contains(@"USB\VID_1&2\A", e.BlockedDevices);
    }

    [Fact]
    public void BlockDevice_Hid_RefusedAndNotPersisted()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "HID\\K", Name = "Klavye", Category = null, IsHid = true });
        var e = E();
        Assert.False(e.BlockDevice("HID\\K"));
        Assert.False(dev.Devices[0].Disabled);
        Assert.Empty(e.BlockedDevices);
    }

    [Fact]
    public void BlockDevice_UnknownId_Refused()
    {
        Assert.False(E().BlockDevice("NOPE"));
    }

    [Fact]
    public void Restore_ReEnablesBlockedDevices_AndClearsRecords()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "U1", Category = Category.UsbStorage });
        var e = E(); e.BlockDevice("U1"); e.Restore();
        Assert.False(dev.Devices[0].Disabled);
        Assert.Empty(e.BlockedDevices);
    }

    [Fact]
    public void Restore_DeviceNoLongerPresent_NotAnError()
    {
        dev.Devices.Add(new DeviceInfo { InstanceId = "U1", Category = Category.UsbStorage });
        var e = E(); e.BlockDevice("U1"); dev.Devices.Clear();
        var r = e.Restore();
        Assert.True(r.Success);
        Assert.Empty(e.BlockedDevices);
    }

    [Fact]
    public void BlockDevice_WhenUnsupported_ReturnsFalseWithLog()
    {
        dev.Supported = false;
        dev.Devices.Add(new DeviceInfo { InstanceId = "U1", Category = Category.UsbStorage });
        Assert.False(E().BlockDevice("U1"));
        Assert.Contains(log.Entries, x => x.Level == "WARN");
    }

    [Fact]
    public void RestoreCategory_OnlyRestoresThatCategory()
    {
        reg.SetDword(Usb, "Start", 3);
        var e = E(); e.Apply(new[] { Category.UsbStorage, Category.CdDvd });
        e.Restore(new[] { Category.UsbStorage });
        Assert.Equal(3, reg.GetDword(Usb, "Start"));
        Assert.Equal(4, reg.GetDword(Cd, "Start"));
        Assert.True(e.IsActive);
    }
}
